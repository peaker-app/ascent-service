using System.Linq.Expressions;
using AscentService.Application.Abstractions;
using AscentService.Application.Ascents.GetAscentSummaries;
using AscentService.Application.Ascents.ListMostClimbedPeaks;
using AscentService.Application.Ascents.ListMyAscents;
using AscentService.Application.Ascents.ListUserAscents;
using AscentService.Domain.Ascents;
using Common.Application.Pagination;
using Microsoft.EntityFrameworkCore;

namespace AscentService.Infrastructure.Persistence.Repositories;

internal sealed class AscentReader(AscentDbContext context) : IAscentReader
{
    public Task<PagedResult<AscentSummaryRow>> ListByUserAsync(
        Guid userId,
        PageRequest page,
        CancellationToken cancellationToken) =>
        PaginateAsync(context.Ascents.Where(ascent => ascent.UserId == userId), OwnerRow, page, cancellationToken);

    public Task<PagedResult<AscentSummaryRow>> ListVisibleByUserAsync(
        UserAscentsFilter filter,
        PageRequest page,
        CancellationToken cancellationToken) =>
        PaginateAsync(
            context.Ascents.Where(ascent =>
                ascent.UserId == filter.UserId
                && filter.Visibilities.Contains(ascent.Visibility)
                && ascent.ModerationStatus == ModerationStatus.Visible),
            VisitorRow,
            page,
            cancellationToken);

    public async Task<IReadOnlyList<AscentFeedSummaryRow>> ListFeedSummariesAsync(
        IReadOnlyCollection<Guid> ascentIds,
        CancellationToken cancellationToken) =>
        await context.Ascents.AsNoTracking()
            .Where(ascent => ascentIds.Contains(ascent.Id))
            .Select(FeedSummaryRow)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AscentFeedSummaryRow>> ListTaggedSummariesAsync(
        Guid companionId,
        int limit,
        CancellationToken cancellationToken) =>
        await context.Ascents.AsNoTracking()
            .Where(ascent => ascent.TaggedCompanions.Any(companion => companion.UserId == companionId)
                && ascent.ModerationStatus == ModerationStatus.Visible
                && !context.DeletedUsers.Any(deletedUser => deletedUser.Id == ascent.UserId))
            .OrderByDescending(ascent => ascent.AscentDate)
            .ThenByDescending(ascent => ascent.Id)
            .Take(limit)
            .Select(FeedSummaryRow)
            .ToListAsync(cancellationToken);

    public async Task<PagedResult<MostClimbedPeakResponse>> ListMostClimbedPeaksAsync(
        PageRequest page,
        CancellationToken cancellationToken)
    {
        IQueryable<MostClimbedPeakRow> peaks = CountPublicAscentsPerPeak();

        int totalCount = await peaks.CountAsync(cancellationToken);

        List<MostClimbedPeakRow> rows = await peaks
            .OrderByDescending(peak => peak.AscentCount)
            .ThenBy(peak => peak.PeakName)
            .ThenBy(peak => peak.PeakId)
            .Skip(page.Skip)
            .Take(page.Size)
            .ToListAsync(cancellationToken);

        return new PagedResult<MostClimbedPeakResponse>(
            [.. rows.Select(row => row.ToResponse())], page.Page, page.Size, totalCount);
    }

    private IQueryable<MostClimbedPeakRow> CountPublicAscentsPerPeak() =>
        context.Ascents.AsNoTracking()
            .Where(ascent => ascent.Visibility == AscentVisibility.Public
                && ascent.ModerationStatus == ModerationStatus.Visible
                && !context.DeletedUsers.Any(deletedUser => deletedUser.Id == ascent.UserId))
            .GroupBy(ascent => ascent.Peak.PeakId)
            .Select(group => new MostClimbedPeakRow
            {
                PeakId = group.Key,
                PeakName = group.Max(ascent => ascent.Peak.Name)!,
                PeakAltitudeMeters = group.Max(ascent => ascent.Peak.AltitudeMeters),
                AscentCount = group.Count()
            });

    private static readonly Expression<Func<Ascent, AscentFeedSummaryRow>> FeedSummaryRow = ascent => new AscentFeedSummaryRow(
        ascent.Id,
        ascent.UserId,
        ascent.Peak.PeakId,
        ascent.Peak.Name,
        ascent.Peak.AltitudeMeters,
        ascent.AscentDate,
        ascent.Visibility,
        ascent.Photos
            .Where(photo => photo.ModerationStatus == ModerationStatus.Visible)
            .OrderBy(photo => photo.Position)
            .Select(photo => photo.CloudinaryPublicId)
            .FirstOrDefault(),
        ascent.ModerationStatus,
        ascent.TaggedCompanions.Select(companion => companion.UserId).ToList());

    private static readonly Expression<Func<Ascent, AscentSummaryRow>> OwnerRow = ascent => new AscentSummaryRow(
        ascent.Id,
        ascent.Peak.PeakId,
        ascent.Peak.Name,
        ascent.Peak.AltitudeMeters,
        ascent.AscentDate,
        ascent.Visibility,
        ascent.Photos.OrderBy(photo => photo.Position).Select(photo => photo.CloudinaryPublicId).FirstOrDefault(),
        ascent.ModerationStatus,
        ascent.TaggedCompanions.Select(companion => companion.UserId).ToList());

    private static readonly Expression<Func<Ascent, AscentSummaryRow>> VisitorRow = ascent => new AscentSummaryRow(
        ascent.Id,
        ascent.Peak.PeakId,
        ascent.Peak.Name,
        ascent.Peak.AltitudeMeters,
        ascent.AscentDate,
        ascent.Visibility,
        ascent.Photos
            .Where(photo => photo.ModerationStatus == ModerationStatus.Visible)
            .OrderBy(photo => photo.Position)
            .Select(photo => photo.CloudinaryPublicId)
            .FirstOrDefault(),
        ascent.ModerationStatus,
        ascent.TaggedCompanions.Select(companion => companion.UserId).ToList());

    private static async Task<PagedResult<AscentSummaryRow>> PaginateAsync(
        IQueryable<Ascent> source,
        Expression<Func<Ascent, AscentSummaryRow>> projection,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        IQueryable<Ascent> ordered = source.AsNoTracking()
            .OrderByDescending(ascent => ascent.AscentDate)
            .ThenByDescending(ascent => ascent.Id);

        int totalCount = await source.CountAsync(cancellationToken);

        List<AscentSummaryRow> items = await ordered
            .Skip(page.Skip)
            .Take(page.Size)
            .Select(projection)
            .ToListAsync(cancellationToken);

        return new PagedResult<AscentSummaryRow>(items, page.Page, page.Size, totalCount);
    }

    private sealed class MostClimbedPeakRow
    {
        public Guid PeakId { get; init; }

        public string PeakName { get; init; } = string.Empty;

        public int PeakAltitudeMeters { get; init; }

        public int AscentCount { get; init; }

        public MostClimbedPeakResponse ToResponse() =>
            new(PeakId, PeakName, PeakAltitudeMeters, AscentCount);
    }
}
