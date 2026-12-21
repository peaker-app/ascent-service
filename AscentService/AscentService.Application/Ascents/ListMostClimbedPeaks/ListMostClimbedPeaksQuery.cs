using Common.Application.Messaging;
using Common.Application.Pagination;

namespace AscentService.Application.Ascents.ListMostClimbedPeaks;

public sealed record ListMostClimbedPeaksQuery(PageRequest Page) : IQuery<PagedResult<MostClimbedPeakResponse>>;
