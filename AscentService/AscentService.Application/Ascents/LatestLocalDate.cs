namespace AscentService.Application.Ascents;

internal static class LatestLocalDate
{
    private static readonly TimeSpan EasternmostOffset = TimeSpan.FromHours(14);

    public static DateOnly At(DateTime utcNow) => DateOnly.FromDateTime(utcNow.Add(EasternmostOffset));
}
