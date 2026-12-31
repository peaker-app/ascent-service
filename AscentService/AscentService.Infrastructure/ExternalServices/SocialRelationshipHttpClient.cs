using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using AscentService.Application.Abstractions;
using AscentService.Domain.Ascents;
using Common.Domain.Results;
using Microsoft.Extensions.Logging;
using Polly;

namespace AscentService.Infrastructure.ExternalServices;

internal sealed class SocialRelationshipHttpClient(
    HttpClient httpClient,
    ILogger<SocialRelationshipHttpClient> logger) : IRelationshipDirectory
{
    private static readonly Uri BatchRoute = new("internal/relationships/batch", UriKind.Relative);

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
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or ExecutionRejectedException or JsonException)
        {
            logger.LogWarning(exception, "The relationship directory could not resolve {OwnerId}", ownerId);

            return Result.Failure<OwnerRelationship>(AscentErrors.RelationshipDirectoryUnavailable);
        }
    }

    public async Task<Result<IReadOnlyDictionary<Guid, OwnerRelationship>>> FindManyAsync(
        Guid viewerId,
        IReadOnlyCollection<Guid> ownerIds,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
                BatchRoute, new RelationshipBatchResource(viewerId, ownerIds), cancellationToken);
            response.EnsureSuccessStatusCode();
            RelationshipResource[]? relationships =
                await response.Content.ReadFromJsonAsync<RelationshipResource[]>(cancellationToken);

            return relationships is null
                ? Result.Failure<IReadOnlyDictionary<Guid, OwnerRelationship>>(AscentErrors.RelationshipDirectoryUnavailable)
                : relationships.ToDictionary(
                    relationship => relationship.OwnerId,
                    relationship => new OwnerRelationship(relationship.Follows, relationship.Blocked));
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or ExecutionRejectedException or JsonException)
        {
            logger.LogWarning(exception, "The relationship directory could not resolve a batch of {Count} owners", ownerIds.Count);

            return Result.Failure<IReadOnlyDictionary<Guid, OwnerRelationship>>(AscentErrors.RelationshipDirectoryUnavailable);
        }
    }
}
