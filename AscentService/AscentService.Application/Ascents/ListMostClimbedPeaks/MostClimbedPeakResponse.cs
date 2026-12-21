namespace AscentService.Application.Ascents.ListMostClimbedPeaks;

public sealed record MostClimbedPeakResponse(
    Guid PeakId,
    string PeakName,
    int PeakAltitudeMeters,
    int AscentCount);
