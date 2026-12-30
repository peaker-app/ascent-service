using AscentService.Application.Abstractions;
using AscentService.Application.Ascents.GetAscentSummaries;
using AscentService.Domain.Ascents;
using Common.Domain.Results;

namespace AscentService.Application.Ascents.Access;

internal sealed class SummaryVisibility(AudienceResolver audienceResolver, IProfileDirectory profileDirectory)
{
    public async Task<IReadOnlyList<AscentFeedSummaryRow>> VisibleAsync(
        IReadOnlyList<AscentFeedSummaryRow> rows,
        Guid? requesterId,
        CancellationToken cancellationToken)
    {
        Guid[] owners = [.. rows.Select(row => row.UserId).Distinct()];
        IReadOnlyDictionary<Guid, AscentAudience> owned =
            await audienceResolver.ResolveManyAsync(owners, requesterId, cancellationToken);
        Dictionary<Guid, AscentAudience> audiences = rows.ToDictionary(
            row => row.Id,
            row => WithCompanionAccess(row, owned[row.UserId], requesterId));
        IReadOnlyDictionary<Guid, OwnerProfileExposure> exposures =
            await ExposuresAsync(rows, audiences, cancellationToken);

        return [.. rows.Where(row => IsVisible(row, audiences[row.Id], exposures))];
    }

    private static AscentAudience WithCompanionAccess(AscentFeedSummaryRow row, AscentAudience audience, Guid? requesterId) =>
        audience is AscentAudience.Stranger && requesterId is Guid viewerId && row.Companions.Contains(viewerId)
            ? AscentAudience.Follower
            : audience;

    private async Task<IReadOnlyDictionary<Guid, OwnerProfileExposure>> ExposuresAsync(
        IReadOnlyList<AscentFeedSummaryRow> rows,
        Dictionary<Guid, AscentAudience> audiences,
        CancellationToken cancellationToken)
    {
        Dictionary<Guid, OwnerProfileExposure> exposures = [];
        IEnumerable<Guid> candidates = rows
            .Where(row => AscentVisibilities.RequiresOwnerProfile(row.Visibility, audiences[row.Id]))
            .Select(row => row.UserId)
            .Distinct();

        foreach (Guid ownerId in candidates)
        {
            Result<OwnerProfileExposure> exposure = await profileDirectory.GetExposureAsync(ownerId, cancellationToken);
            exposures[ownerId] = exposure.IsSuccess ? exposure.Value : OwnerProfileExposure.NotVisible;
        }

        return exposures;
    }

    private static bool IsVisible(
        AscentFeedSummaryRow row,
        AscentAudience audience,
        IReadOnlyDictionary<Guid, OwnerProfileExposure> exposures) =>
        (audience is AscentAudience.Owner || row.ModerationStatus is ModerationStatus.Visible)
        && AscentVisibilities.IsVisibleTo(row.Visibility, audience)
        && (!AscentVisibilities.RequiresOwnerProfile(row.Visibility, audience)
            || AscentVisibilities.IsAllowedBy(exposures[row.UserId], row.Visibility, audience));
}
