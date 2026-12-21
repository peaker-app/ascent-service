using AscentService.Application.Ascents.ListMostClimbedPeaks;
using Common.Application.Pagination;

namespace AscentService.API.Requests;

public sealed record ListMostClimbedPeaksRequest(
    int Page = PageRequest.MinPage,
    int Size = PageRequest.DefaultSize)
{
    public ListMostClimbedPeaksQuery ToQuery() => new(new PageRequest(Page, Size));
}
