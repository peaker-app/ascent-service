using AscentService.Application.Abstractions;
using AscentService.Application.Ascents.Access;
using AscentService.Application.Ascents.Mappings;
using AscentService.Domain.Ascents;
using Common.Application.Messaging;
using Common.Domain.Results;

namespace AscentService.Application.Ascents.GetAscentSummaries;

internal sealed class GetAscentSummariesQueryHandler(
    IAscentReader ascentReader,
    SummaryVisibility summaryVisibility,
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
        IReadOnlyList<AscentFeedSummaryRow> visible =
            await summaryVisibility.VisibleAsync(rows, query.RequesterId, cancellationToken);

        return visible.Select(row => row.ToResponse(photoUrlSigner)).ToList();
    }
}
