using AscentService.Domain.Ascents;

namespace AscentService.Application.Ascents.GetAscentSummaries;

public sealed record AscentFeedSummaryRow(
    Guid Id,
    Guid UserId,
    Guid PeakId,
    string PeakName,
    int PeakAltitudeMeters,
    DateOnly AscentDate,
    AscentVisibility Visibility,
    string? ThumbnailPublicId,
    ModerationStatus ModerationStatus = ModerationStatus.Visible,
    IReadOnlyList<Guid>? CompanionIds = null)
{
    public IReadOnlyList<Guid> Companions => CompanionIds ?? [];
}
