using System.Collections.Concurrent;
using AscentService.Application.Abstractions;
using AscentService.Domain.Ascents;
using Common.Domain.Results;

namespace AscentService.IntegrationTests.Fakes;

internal sealed class FakeRelationshipDirectory : IRelationshipDirectory
{
    private readonly ConcurrentDictionary<(Guid Follower, Guid Followee), bool> _follows = new();
    private readonly ConcurrentDictionary<(Guid Blocker, Guid Blocked), bool> _blocks = new();

    private int _lookups;
    private int _batchLookups;

    public bool IsDown { get; set; }

    public int Lookups => _lookups;

    public int BatchLookups => _batchLookups;

    public void Follow(Guid followerId, Guid followeeId) => _follows[(followerId, followeeId)] = true;

    public void Unfollow(Guid followerId, Guid followeeId) => _follows.TryRemove((followerId, followeeId), out _);

    public void Block(Guid blockerId, Guid blockedId) => _blocks[(blockerId, blockedId)] = true;

    public void ResetLookups()
    {
        Interlocked.Exchange(ref _lookups, 0);
        Interlocked.Exchange(ref _batchLookups, 0);
    }

    public Task<Result<OwnerRelationship>> GetAsync(Guid viewerId, Guid ownerId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _lookups);

        if (IsDown)
        {
            return Task.FromResult(Result.Failure<OwnerRelationship>(AscentErrors.RelationshipDirectoryUnavailable));
        }

        return Task.FromResult(Result.Success(RelationshipBetween(viewerId, ownerId)));
    }

    public Task<Result<IReadOnlyDictionary<Guid, OwnerRelationship>>> FindManyAsync(
        Guid viewerId,
        IReadOnlyCollection<Guid> ownerIds,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _batchLookups);

        if (IsDown)
        {
            return Task.FromResult(
                Result.Failure<IReadOnlyDictionary<Guid, OwnerRelationship>>(AscentErrors.RelationshipDirectoryUnavailable));
        }

        IReadOnlyDictionary<Guid, OwnerRelationship> relationships =
            ownerIds.ToDictionary(ownerId => ownerId, ownerId => RelationshipBetween(viewerId, ownerId));

        return Task.FromResult(Result.Success(relationships));
    }

    private OwnerRelationship RelationshipBetween(Guid viewerId, Guid ownerId)
    {
        bool blocked = _blocks.ContainsKey((viewerId, ownerId)) || _blocks.ContainsKey((ownerId, viewerId));
        bool follows = !blocked && _follows.ContainsKey((viewerId, ownerId));

        return new OwnerRelationship(follows, blocked);
    }
}
