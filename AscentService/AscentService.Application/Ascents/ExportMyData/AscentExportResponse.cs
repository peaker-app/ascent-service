using AscentService.Application.Ascents.GetAscentById;

namespace AscentService.Application.Ascents.ExportMyData;

public sealed record AscentExportResponse(
    Guid UserId,
    int TotalAscents,
    IReadOnlyList<AscentResponse> Ascents,
    IReadOnlyList<TaggedAscentExport> TaggedIn);

public sealed record TaggedAscentExport(Guid AscentId, Guid OwnerId, Guid PeakId, string PeakName, DateOnly AscentDate);
