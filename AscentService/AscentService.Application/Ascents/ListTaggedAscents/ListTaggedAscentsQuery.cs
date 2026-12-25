using AscentService.Application.Ascents.GetAscentSummaries;
using Common.Application.Messaging;
using Common.Application.Pagination;

namespace AscentService.Application.Ascents.ListTaggedAscents;

public sealed record ListTaggedAscentsQuery(Guid TargetUserId, Guid? RequesterId, PageRequest Page)
    : IQuery<PagedResult<AscentFeedSummaryResponse>>
{
    public const int MaxScanned = 500;
}
