using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AscentService.Application.Abstractions;
using AscentService.Domain.Ascents;
using Common.Domain.Results;
using Microsoft.Extensions.Logging;
using Polly;

namespace AscentService.Infrastructure.ExternalServices;

internal sealed class AccountProfileHttpClient(HttpClient httpClient, ILogger<AccountProfileHttpClient> logger)
    : IProfileDirectory
{
    private const string PrivateVisibility = "Private";

    public async Task<Result<OwnerProfileExposure>> GetExposureAsync(Guid userId, CancellationToken cancellationToken)
    {
        Uri route = new(string.Create(CultureInfo.InvariantCulture, $"api/profiles/{userId}"), UriKind.Relative);

        try
        {
            using HttpResponseMessage response = await httpClient.GetAsync(route, cancellationToken);

            return response.StatusCode switch
            {
                HttpStatusCode.OK => await ReadVisibilityAsync(response, cancellationToken),
                HttpStatusCode.NotFound => Result.Success(OwnerProfileExposure.NotVisible),
                _ => Result.Failure<OwnerProfileExposure>(AscentErrors.ProfileDirectoryUnavailable)
            };
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or ExecutionRejectedException or JsonException)
        {
            logger.LogWarning(exception, "The profile directory could not resolve {UserId}", userId);

            return Result.Failure<OwnerProfileExposure>(AscentErrors.ProfileDirectoryUnavailable);
        }
    }

    private static async Task<Result<OwnerProfileExposure>> ReadVisibilityAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        ProfileVisibilityResource? profile =
            await response.Content.ReadFromJsonAsync<ProfileVisibilityResource>(cancellationToken);

        if (profile is null)
        {
            return Result.Failure<OwnerProfileExposure>(AscentErrors.ProfileDirectoryUnavailable);
        }

        return profile.Visibility is PrivateVisibility ? OwnerProfileExposure.Private : OwnerProfileExposure.Public;
    }
}
