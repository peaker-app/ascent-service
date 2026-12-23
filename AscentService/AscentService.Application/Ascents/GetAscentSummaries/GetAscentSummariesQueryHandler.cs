using AscentService.Application.Abstractions;
using AscentService.Application.Ascents.Access;
using AscentService.Application.Ascents.Mappings;
using AscentService.Domain.Ascents;
using Common.Application.Messaging;
using Common.Domain.Results;

namespace AscentService.Application.Ascents.GetAscentSummaries;

internal sealed class GetAscentSummariesQueryHandler(
    IAscentReader ascentReader,
    AudienceResolver audienceResolver,
    IProfileDirectory profileDirectory,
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
        Guid[] owners = [.. rows.Select(row => row.UserId).Distinct()];
        IReadOnlyDictionary<Guid, AscentAudience> audiences =
            await audienceResolver.ResolveManyAsync(owners, query.RequesterId, cancellationToken);
        IReadOnlyDictionary<Guid, OwnerProfileExposure> exposures = await ExposuresAsync(rows, audiences, cancellationToken);

        return rows
            .Where(row => IsVisible(row, audiences[row.UserId], exposures))
            .Select(row => row.ToResponse(photoUrlSigner))
            .ToList();
    }

    private async Task<IReadOnlyDictionary<Guid, OwnerProfileExposure>> ExposuresAsync(
        IReadOnlyList<AscentFeedSummaryRow> rows,
        IReadOnlyDictionary<Guid, AscentAudience> audiences,
        CancellationToken cancellationToken)
    {
        Dictionary<Guid, OwnerProfileExposure> exposures = [];
        IEnumerable<Guid> candidates = rows
            .Where(row => AscentVisibilities.RequiresOwnerProfile(row.Visibility, audiences[row.UserId]))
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
