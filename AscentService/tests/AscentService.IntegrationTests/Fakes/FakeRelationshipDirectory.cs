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

    public bool IsDown { get; set; }

    public int Lookups => _lookups;

    public void Follow(Guid followerId, Guid followeeId) => _follows[(followerId, followeeId)] = true;

    public void Unfollow(Guid followerId, Guid followeeId) => _follows.TryRemove((followerId, followeeId), out _);

    public void Block(Guid blockerId, Guid blockedId) => _blocks[(blockerId, blockedId)] = true;

    public void ResetLookups() => Interlocked.Exchange(ref _lookups, 0);

    public Task<Result<OwnerRelationship>> GetAsync(Guid viewerId, Guid ownerId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _lookups);

        if (IsDown)
        {
            return Task.FromResult(Result.Failure<OwnerRelationship>(AscentErrors.RelationshipDirectoryUnavailable));
        }

        bool blocked = _blocks.ContainsKey((viewerId, ownerId)) || _blocks.ContainsKey((ownerId, viewerId));
        bool follows = !blocked && _follows.ContainsKey((viewerId, ownerId));

        return Task.FromResult(Result.Success(new OwnerRelationship(follows, blocked)));
    }
}
