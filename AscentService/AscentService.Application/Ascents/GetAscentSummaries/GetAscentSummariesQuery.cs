using Common.Application.Messaging;

namespace AscentService.Application.Ascents.GetAscentSummaries;

public sealed record GetAscentSummariesQuery(IReadOnlyCollection<Guid> AscentIds, Guid? RequesterId)
    : IQuery<IReadOnlyList<AscentFeedSummaryResponse>>
{
    public const int MaxIds = 100;
}
