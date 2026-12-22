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

    private static AscentAudience AudienceOf(OwnerRelationship relationship)
    {
        if (relationship.Blocked)
        {
            return AscentAudience.Blocked;
        }

        return relationship.Follows ? AscentAudience.Follower : AscentAudience.Stranger;
    }
}
