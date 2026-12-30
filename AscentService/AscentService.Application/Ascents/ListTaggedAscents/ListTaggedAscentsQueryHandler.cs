using AscentService.Application.Abstractions;
using AscentService.Application.Ascents.Access;
using AscentService.Application.Ascents.GetAscentSummaries;
using AscentService.Application.Ascents.Mappings;
using AscentService.Domain.Ascents;
using Common.Application.Messaging;
using Common.Application.Pagination;
using Common.Domain.Results;

namespace AscentService.Application.Ascents.ListTaggedAscents;

internal sealed class ListTaggedAscentsQueryHandler(
    IAscentReader ascentReader,
    ProfileListing profileListing,
    SummaryVisibility summaryVisibility,
    CompanionAccess companionAccess,
    IPhotoUrlSigner photoUrlSigner) : IQueryHandler<ListTaggedAscentsQuery, PagedResult<AscentFeedSummaryResponse>>
{
    public async Task<Result<PagedResult<AscentFeedSummaryResponse>>> Handle(
        ListTaggedAscentsQuery query,
        CancellationToken cancellationToken)
    {
        Result page = query.Page.Validate();

        if (page.IsFailure)
        {
            return Result.Failure<PagedResult<AscentFeedSummaryResponse>>(page.Error);
        }

        Result<AscentAudience> listable =
            await profileListing.AudienceAsync(query.TargetUserId, query.RequesterId, cancellationToken);

        if (listable.IsFailure)
        {
            return Result.Failure<PagedResult<AscentFeedSummaryResponse>>(listable.Error);
        }

        IReadOnlyList<AscentFeedSummaryRow> rows = await VisibleTaggedAsync(query, cancellationToken);

        return new PagedResult<AscentFeedSummaryResponse>(
            [.. rows.Skip(query.Page.Skip).Take(query.Page.Size).Select(row => row.ToResponse(photoUrlSigner))],
            query.Page.Page,
            query.Page.Size,
            rows.Count);
    }

    private async Task<IReadOnlyList<AscentFeedSummaryRow>> VisibleTaggedAsync(
        ListTaggedAscentsQuery query,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<AscentFeedSummaryRow> tagged = await ascentReader.ListTaggedSummariesAsync(
            query.TargetUserId, ListTaggedAscentsQuery.MaxScanned, cancellationToken);
        IReadOnlyList<AscentFeedSummaryRow> visible =
            await summaryVisibility.VisibleAsync(tagged, query.RequesterId, cancellationToken);
        IReadOnlySet<Guid> unblockedOwners = await companionAccess.VisibleAsync(
            query.TargetUserId, [.. visible.Select(row => row.UserId)], cancellationToken);

        return [.. visible.Where(row => unblockedOwners.Contains(row.UserId))];
    }
}
