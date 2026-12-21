using AscentService.Application.Abstractions;
using Common.Application.Messaging;
using Common.Application.Pagination;
using Common.Domain.Results;

namespace AscentService.Application.Ascents.ListMostClimbedPeaks;

internal sealed class ListMostClimbedPeaksQueryHandler(IAscentReader ascentReader)
    : IQueryHandler<ListMostClimbedPeaksQuery, PagedResult<MostClimbedPeakResponse>>
{
    public async Task<Result<PagedResult<MostClimbedPeakResponse>>> Handle(
        ListMostClimbedPeaksQuery query,
        CancellationToken cancellationToken)
    {
        Result validation = query.Page.Validate();

        if (validation.IsFailure)
        {
            return Result.Failure<PagedResult<MostClimbedPeakResponse>>(validation.Error);
        }

        return await ascentReader.ListMostClimbedPeaksAsync(query.Page, cancellationToken);
    }
}
