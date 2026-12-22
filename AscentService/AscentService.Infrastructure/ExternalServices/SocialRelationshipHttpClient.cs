using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using AscentService.Application.Abstractions;
using AscentService.Domain.Ascents;
using Common.Domain.Results;
using Microsoft.Extensions.Logging;

namespace AscentService.Infrastructure.ExternalServices;

internal sealed class SocialRelationshipHttpClient(
    HttpClient httpClient,
    ILogger<SocialRelationshipHttpClient> logger) : IRelationshipDirectory
{
    public async Task<Result<OwnerRelationship>> GetAsync(Guid viewerId, Guid ownerId, CancellationToken cancellationToken)
    {
        Uri route = new(
            string.Create(CultureInfo.InvariantCulture, $"internal/relationships/{viewerId}/{ownerId}"),
            UriKind.Relative);

        try
        {
            RelationshipResource? relationship =
                await httpClient.GetFromJsonAsync<RelationshipResource>(route, cancellationToken);

            return relationship is null
                ? Result.Failure<OwnerRelationship>(AscentErrors.RelationshipDirectoryUnavailable)
                : new OwnerRelationship(relationship.Follows, relationship.Blocked);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(exception, "The relationship directory could not resolve {OwnerId}", ownerId);

            return Result.Failure<OwnerRelationship>(AscentErrors.RelationshipDirectoryUnavailable);
        }
    }
}
