using AscentService.Application.Abstractions;
using AscentService.Domain.Ascents;
using Common.Domain.Results;

namespace AscentService.Application.Ascents.Access;

internal sealed class AudienceResolver(IRelationshipDirectory relationshipDirectory)
{
    public async Task<AscentAudience> ResolveAsync(
        Guid ownerId,
        Guid? requesterId,
        CancellationToken cancellationToken)
    {
        if (requesterId == ownerId)
        {
            return AscentAudience.Owner;
        }

        if (requesterId is not Guid viewerId)
        {
            return AscentAudience.Stranger;
        }

        Result<OwnerRelationship> relationship =
            await relationshipDirectory.GetAsync(viewerId, ownerId, cancellationToken);

        return relationship.IsSuccess ? AudienceOf(relationship.Value) : AscentAudience.Stranger;
    }

    public async Task<IReadOnlyDictionary<Guid, AscentAudience>> ResolveManyAsync(
        IReadOnlyCollection<Guid> ownerIds,
        Guid? requesterId,
        CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, OwnerRelationship> relationships =
            await RelationshipsWithAsync(ownerIds, requesterId, cancellationToken);

        return ownerIds.ToDictionary(
            ownerId => ownerId,
            ownerId => ownerId == requesterId
                ? AscentAudience.Owner
                : AudienceOf(relationships.GetValueOrDefault(ownerId, OwnerRelationship.None)));
    }

    private async Task<IReadOnlyDictionary<Guid, OwnerRelationship>> RelationshipsWithAsync(
        IReadOnlyCollection<Guid> ownerIds,
        Guid? requesterId,
        CancellationToken cancellationToken)
    {
        Guid[] others = [.. ownerIds.Where(ownerId => ownerId != requesterId)];

        if (requesterId is not Guid viewerId || others.Length == 0)
        {
            return new Dictionary<Guid, OwnerRelationship>();
        }

        Result<IReadOnlyDictionary<Guid, OwnerRelationship>> relationships =
            await relationshipDirectory.FindManyAsync(viewerId, others, cancellationToken);

        return relationships.IsSuccess ? relationships.Value : new Dictionary<Guid, OwnerRelationship>();
    }

    private static AscentAudience AudienceOf(OwnerRelationship relationship)
    {
        if (relationship.Blocked)
        {
            return AscentAudience.Blocked;
        }

        return relationship.Follows ? AscentAudience.Follower : AscentAudience.Stranger;
    }
}
