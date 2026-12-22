using System.Globalization;
using AscentService.Application.Abstractions;
using Common.Domain.Results;
using Microsoft.Extensions.Caching.Memory;

namespace AscentService.Infrastructure.ExternalServices;

public sealed class CachingRelationshipDirectory(IRelationshipDirectory inner, IMemoryCache cache)
    : IRelationshipDirectory
{
    private static readonly TimeSpan StrangerLifetime = TimeSpan.FromSeconds(30);

    public async Task<Result<OwnerRelationship>> GetAsync(
        Guid viewerId,
        Guid ownerId,
        CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(KeyFor(viewerId, ownerId), out OwnerRelationship? cached) && cached is not null)
        {
            return cached;
        }

        Result<OwnerRelationship> relationship = await inner.GetAsync(viewerId, ownerId, cancellationToken);

        if (relationship.IsSuccess && relationship.Value == OwnerRelationship.None)
        {
            cache.Set(KeyFor(viewerId, ownerId), relationship.Value, StrangerLifetime);
        }

        return relationship;
    }

    public Task<Result<IReadOnlyDictionary<Guid, OwnerRelationship>>> FindManyAsync(
        Guid viewerId,
        IReadOnlyCollection<Guid> ownerIds,
        CancellationToken cancellationToken) =>
        inner.FindManyAsync(viewerId, ownerIds, cancellationToken);

    public static void Evict(IMemoryCache cache, Guid followerId, Guid followeeId) =>
        cache.Remove(KeyFor(followerId, followeeId));

    private static string KeyFor(Guid viewerId, Guid ownerId) =>
        string.Create(CultureInfo.InvariantCulture, $"relationship-directory:{viewerId}:{ownerId}");
}
