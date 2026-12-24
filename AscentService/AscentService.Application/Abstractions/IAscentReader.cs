using AscentService.Application.Ascents.GetAscentSummaries;
using AscentService.Application.Ascents.ListMostClimbedPeaks;
using AscentService.Application.Ascents.ListMyAscents;
using AscentService.Application.Ascents.ListUserAscents;
using Common.Application.Pagination;

namespace AscentService.Application.Abstractions;

public interface IAscentReader
{
    Task<PagedResult<AscentSummaryRow>> ListByUserAsync(
        Guid userId,
        PageRequest page,
        CancellationToken cancellationToken);

    Task<PagedResult<AscentSummaryRow>> ListVisibleByUserAsync(
        UserAscentsFilter filter,
        PageRequest page,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AscentFeedSummaryRow>> ListFeedSummariesAsync(
        IReadOnlyCollection<Guid> ascentIds,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AscentFeedSummaryRow>> ListTaggedSummariesAsync(
        Guid companionId,
        int limit,
        CancellationToken cancellationToken);

    Task<PagedResult<MostClimbedPeakResponse>> ListMostClimbedPeaksAsync(
        PageRequest page,
        CancellationToken cancellationToken);
}
