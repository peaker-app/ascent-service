namespace AscentService.Application.Ascents.GetAscentSummaries;

public sealed record AscentFeedSummaryResponse(
    Guid Id,
    Guid UserId,
    Guid PeakId,
    string PeakName,
    int PeakAltitudeMeters,
    DateOnly AscentDate,
    string Visibility,
    string? ThumbnailUrl);
