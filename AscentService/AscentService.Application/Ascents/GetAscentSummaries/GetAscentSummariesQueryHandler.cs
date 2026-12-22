using AscentService.Application.Abstractions;
using AscentService.Application.Ascents.Access;
using AscentService.Application.Ascents.Mappings;
using AscentService.Domain.Ascents;
using Common.Application.Messaging;
using Common.Domain.Results;

namespace AscentService.Application.Ascents.GetAscentSummaries;

internal sealed class GetAscentSummariesQueryHandler(
    IAscentReader ascentReader,
    AudienceResolver audienceResolver,
    IProfileDirectory profileDirectory,
    IPhotoUrlSigner photoUrlSigner) : IQueryHandler<GetAscentSummariesQuery, IReadOnlyList<AscentFeedSummaryResponse>>
{
    public async Task<Result<IReadOnlyList<AscentFeedSummaryResponse>>> Handle(
        GetAscentSummariesQuery query,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. query.AscentIds.Distinct()];

        if (ids.Length > GetAscentSummariesQuery.MaxIds)
        {
            return Result.Failure<IReadOnlyList<AscentFeedSummaryResponse>>(AscentErrors.SummaryTooManyIds);
        }

        IReadOnlyList<AscentFeedSummaryRow> rows =
            ids.Length == 0 ? [] : await ascentReader.ListFeedSummariesAsync(ids, cancellationToken);
        Guid[] owners = [.. rows.Select(row => row.UserId).Distinct()];
        IReadOnlyDictionary<Guid, AscentAudience> audiences =
            await audienceResolver.ResolveManyAsync(owners, query.RequesterId, cancellationToken);
        IReadOnlySet<Guid> publicOwners = await PublicOwnersAsync(rows, audiences, cancellationToken);

        return rows
            .Where(row => IsVisible(row, audiences[row.UserId], publicOwners))
            .Select(row => row.ToResponse(photoUrlSigner))
            .ToList();
    }

    private async Task<IReadOnlySet<Guid>> PublicOwnersAsync(
        IReadOnlyList<AscentFeedSummaryRow> rows,
        IReadOnlyDictionary<Guid, AscentAudience> audiences,
        CancellationToken cancellationToken)
    {
        HashSet<Guid> publicOwners = [];
        IEnumerable<Guid> candidates = rows
            .Where(row => AscentVisibilities.RequiresPublicProfile(row.Visibility, audiences[row.UserId]))
            .Select(row => row.UserId)
            .Distinct();

        foreach (Guid ownerId in candidates)
        {
            Result<bool> isPublic = await profileDirectory.IsProfilePublicAsync(ownerId, cancellationToken);

            if (isPublic.IsSuccess && isPublic.Value)
            {
                publicOwners.Add(ownerId);
            }
        }

        return publicOwners;
    }

    private static bool IsVisible(AscentFeedSummaryRow row, AscentAudience audience, IReadOnlySet<Guid> publicOwners) =>
        AscentVisibilities.IsVisibleTo(row.Visibility, audience)
        && (!AscentVisibilities.RequiresPublicProfile(row.Visibility, audience) || publicOwners.Contains(row.UserId));
}
