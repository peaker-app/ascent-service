using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AscentService.Application.Abstractions;
using AscentService.Domain.Ascents;
using Common.Domain.Results;
using Microsoft.Extensions.Logging;

namespace AscentService.Infrastructure.ExternalServices;

internal sealed class AccountProfileHttpClient(HttpClient httpClient, ILogger<AccountProfileHttpClient> logger)
    : IProfileDirectory
{
    private const string PublicVisibility = "Public";

    public async Task<Result<bool>> IsProfilePublicAsync(Guid userId, CancellationToken cancellationToken)
    {
        Uri route = new(string.Create(CultureInfo.InvariantCulture, $"api/profiles/{userId}"), UriKind.Relative);

        try
        {
            using HttpResponseMessage response = await httpClient.GetAsync(route, cancellationToken);

            return response.StatusCode switch
            {
                HttpStatusCode.OK => await ReadVisibilityAsync(response, cancellationToken),
                HttpStatusCode.NotFound => Result.Success(false),
                _ => Result.Failure<bool>(AscentErrors.ProfileDirectoryUnavailable)
            };
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(exception, "The profile directory could not resolve {UserId}", userId);

            return Result.Failure<bool>(AscentErrors.ProfileDirectoryUnavailable);
        }
    }

    private static async Task<Result<bool>> ReadVisibilityAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        ProfileVisibilityResource? profile =
            await response.Content.ReadFromJsonAsync<ProfileVisibilityResource>(cancellationToken);

        return profile is null
            ? Result.Failure<bool>(AscentErrors.ProfileDirectoryUnavailable)
            : Result.Success(profile.Visibility is null or PublicVisibility);
    }
}
