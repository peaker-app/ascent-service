using AscentService.Application.Abstractions;
using AscentService.Domain.Ascents;
using Common.Domain.Results;

namespace AscentService.Application.Ascents.Access;

internal sealed class CompanionAccess(
    IRelationshipDirectory relationshipDirectory,
    IConfirmedUserDirectory confirmedUserDirectory,
    IDeletedUserDirectory deletedUserDirectory)
{
    public async Task<Result<IReadOnlyList<Guid>>> EligibleAsync(
        Guid ownerId,
        IEnumerable<Guid> candidates,
        CancellationToken cancellationToken)
    {
        List<Guid> known = await KnownUsersAsync(ownerId, candidates, cancellationToken);

        if (known.Count == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Result<IReadOnlyDictionary<Guid, OwnerRelationship>> relationships =
            await relationshipDirectory.FindManyAsync(ownerId, known, cancellationToken);

        return relationships.IsFailure
            ? Result.Failure<IReadOnlyList<Guid>>(AscentErrors.RelationshipDirectoryUnavailable)
            : Result.Success<IReadOnlyList<Guid>>(Unblocked(known, relationships.Value));
    }

    public async Task<IReadOnlySet<Guid>> VisibleAsync(
        Guid ownerId,
        IReadOnlyCollection<Guid> companionIds,
        CancellationToken cancellationToken)
    {
        Guid[] others = [.. companionIds.Distinct().Where(companionId => companionId != ownerId)];

        if (others.Length == 0)
        {
            return new HashSet<Guid>();
        }

        Result<IReadOnlyDictionary<Guid, OwnerRelationship>> relationships =
            await relationshipDirectory.FindManyAsync(ownerId, others, cancellationToken);

        return relationships.IsFailure ? new HashSet<Guid>() : [.. Unblocked(others, relationships.Value)];
    }

    private async Task<List<Guid>> KnownUsersAsync(
        Guid ownerId,
        IEnumerable<Guid> candidates,
        CancellationToken cancellationToken)
    {
        List<Guid> known = [];

        foreach (Guid candidate in candidates.Distinct().Where(candidate => candidate != ownerId))
        {
            if (await confirmedUserDirectory.IsConfirmedAsync(candidate, cancellationToken)
                && !await deletedUserDirectory.IsDeletedAsync(candidate, cancellationToken))
            {
                known.Add(candidate);
            }
        }

        return known;
    }

    private static List<Guid> Unblocked(
        IEnumerable<Guid> userIds,
        IReadOnlyDictionary<Guid, OwnerRelationship> relationships) =>
        [.. userIds.Where(userId => !relationships.GetValueOrDefault(userId, OwnerRelationship.None).Blocked)];
}
