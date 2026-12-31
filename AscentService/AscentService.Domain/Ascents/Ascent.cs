using AscentService.Domain.Ascents.Events;
using Common.Domain.Abstractions;
using Common.Domain.Results;

namespace AscentService.Domain.Ascents;

public sealed class Ascent : AggregateRoot
{
    public const int MaxPhotos = 3;
    public const int MaxCompanionsLength = 500;
    public const int MaxRouteNotesLength = 2000;
    public const int MaxCompanions = 10;

    private static readonly DateOnly MinimumAscentDate = new(1900, 1, 1);

    private readonly List<AscentPhoto> _photos = [];
    private readonly List<AscentCompanion> _companions = [];

    private Ascent()
    {
    }

    private Ascent(Guid id, AscentDraft draft) : base(id)
    {
        UserId = draft.UserId;
        Peak = draft.Peak;
        ClientAscentId = draft.ClientAscentId;
        Apply(draft.Details);
        ReplaceCompanions(draft.CompanionIds ?? []);
    }

    public Guid UserId { get; private set; }

    public Guid? ClientAscentId { get; private set; }

    public PeakSnapshot Peak { get; private set; } = null!;

    public DateOnly AscentDate { get; private set; }

    public string? Companions { get; private set; }

    public string? RouteNotes { get; private set; }

    public AscentConditions Conditions { get; private set; } = AscentConditions.Unreported;

    public AscentVisibility Visibility { get; private set; }

    public ModerationStatus ModerationStatus { get; private set; }

    public bool IsHidden => ModerationStatus is ModerationStatus.Hidden;

    public IReadOnlyCollection<AscentPhoto> Photos => [.. _photos.OrderBy(photo => photo.Position)];

    public bool HasRoomForPhotos => _photos.Count < MaxPhotos;

    public IReadOnlyCollection<AscentCompanion> TaggedCompanions => _companions;

    public IReadOnlyList<Guid> CompanionIds => [.. _companions.Select(companion => companion.UserId)];

    public static Result CheckCompanions(int count, AscentVisibility visibility)
    {
        if (count > MaxCompanions)
        {
            return Result.Failure(AscentErrors.TooManyCompanions);
        }

        return count > 0 && visibility is AscentVisibility.Private
            ? Result.Failure(AscentErrors.CompanionsRequirePublicAudience)
            : Result.Success();
    }

    public static Result<Ascent> Create(AscentDraft draft, DateOnly latestDate)
    {
        Result validation = ValidateWithCompanions(draft.Details, latestDate, draft.CompanionIds?.Count ?? 0);

        if (validation.IsFailure)
        {
            return Result.Failure<Ascent>(validation.Error);
        }

        Ascent ascent = new(Guid.CreateVersion7(), draft);

        ascent.Raise(new AscentRegisteredDomainEvent(
            ascent.Id,
            ascent.UserId,
            ascent.Peak.PeakId,
            ascent.Peak.Name,
            ascent.Peak.AltitudeMeters,
            ascent.AscentDate,
            ascent.Visibility.ToString(),
            RegisteredAtUtc: null,
            ascent.ModerationStatus.ToString(),
            ascent.CompanionIds));

        return ascent;
    }

    public Result Amend(AscentDetails details, DateOnly latestDate, IReadOnlyCollection<Guid>? companionIds = null)
    {
        IReadOnlyCollection<Guid> companions = companionIds ?? CompanionIds;
        Result validation = ValidateWithCompanions(details, latestDate, companions.Count);

        if (validation.IsFailure)
        {
            return validation;
        }

        Apply(details);
        ReplaceCompanions(companions);
        RaiseUpdated();

        return Result.Success();
    }

    public bool IsCompanion(Guid? userId) =>
        userId is Guid candidate && _companions.Exists(companion => companion.UserId == candidate);

    public AscentAudience WithCompanionAccess(AscentAudience audience, Guid? requesterId) =>
        audience is AscentAudience.Stranger && IsCompanion(requesterId) ? AscentAudience.Follower : audience;

    public void RemoveCompanion(Guid userId)
    {
        if (_companions.RemoveAll(companion => companion.UserId == userId) > 0)
        {
            RaiseUpdated();
        }
    }

    public void Hide() => Moderate(ModerationStatus.Hidden);

    public void Restore() => Moderate(ModerationStatus.Visible);

    public Result HidePhoto(Guid photoId) => ModeratePhoto(photoId, ModerationStatus.Hidden);

    public Result RestorePhoto(Guid photoId) => ModeratePhoto(photoId, ModerationStatus.Visible);

    public Result<AscentPhoto> AddPhoto(PhotoUpload upload, DateTime uploadedAtUtc)
    {
        if (_photos.Count >= MaxPhotos)
        {
            return Result.Failure<AscentPhoto>(AscentErrors.PhotoLimitReached);
        }

        AscentPhoto photo = AscentPhoto.Create(upload, (short)_photos.Count, uploadedAtUtc);
        _photos.Add(photo);
        Raise(new AscentPhotoStoredDomainEvent(Id, photo.CloudinaryPublicId));

        return photo;
    }

    public Result RemovePhoto(Guid photoId)
    {
        AscentPhoto? photo = _photos.Find(candidate => candidate.Id == photoId);

        if (photo is null)
        {
            return Result.Failure(AscentErrors.PhotoNotFound(photoId));
        }

        _photos.Remove(photo);
        Raise(new AscentPhotoRemovedDomainEvent(Id, photo.CloudinaryPublicId));
        Reindex();

        return Result.Success();
    }

    public void SyncPeak(string name, int altitudeMeters)
    {
        if (string.Equals(Peak.Name, name, StringComparison.Ordinal) && Peak.AltitudeMeters == altitudeMeters)
        {
            return;
        }

        Peak = Peak with { Name = name, AltitudeMeters = altitudeMeters };
    }

    public void Republish() => Raise(new AscentRegisteredDomainEvent(
        Id,
        UserId,
        Peak.PeakId,
        Peak.Name,
        Peak.AltitudeMeters,
        AscentDate,
        Visibility.ToString(),
        CreatedAtUtc,
        ModerationStatus.ToString(),
        CompanionIds));

    public void MarkDeleted()
    {
        Raise(new AscentDeletedDomainEvent(Id, UserId, Peak.PeakId, AscentDate));

        foreach (AscentPhoto photo in _photos)
        {
            Raise(new AscentPhotoRemovedDomainEvent(Id, photo.CloudinaryPublicId));
        }
    }

    public bool IsOwnedBy(Guid userId) => UserId == userId;

    public bool IsPrivateFor(Guid? requesterId) =>
        (Visibility is AscentVisibility.Private || IsHidden) && requesterId != UserId;

    public bool IsVisibleTo(AscentAudience audience) =>
        (audience is AscentAudience.Owner || !IsHidden) && AscentVisibilities.IsVisibleTo(Visibility, audience);

    public bool RequiresOwnerProfileFor(AscentAudience audience) =>
        AscentVisibilities.RequiresOwnerProfile(Visibility, audience);

    public bool IsAllowedBy(OwnerProfileExposure exposure, AscentAudience audience) =>
        AscentVisibilities.IsAllowedBy(exposure, Visibility, audience);

    private static Result ValidateWithCompanions(AscentDetails details, DateOnly latestDate, int companionCount)
    {
        Result validation = Validate(details, latestDate);

        return validation.IsFailure ? validation : CheckCompanions(companionCount, details.Visibility);
    }

    private static Result Validate(AscentDetails details, DateOnly latestDate)
    {
        if (details.AscentDate > latestDate)
        {
            return Result.Failure(AscentErrors.DateInFuture);
        }

        if (details.AscentDate < MinimumAscentDate)
        {
            return Result.Failure(AscentErrors.DateTooOld);
        }

        if (details.Companions is { Length: > MaxCompanionsLength })
        {
            return Result.Failure(AscentErrors.CompanionsTooLong);
        }

        return details.RouteNotes is { Length: > MaxRouteNotesLength }
            ? Result.Failure(AscentErrors.RouteNotesTooLong)
            : Result.Success();
    }

    private void Apply(AscentDetails details)
    {
        AscentDate = details.AscentDate;
        Companions = details.Companions;
        RouteNotes = details.RouteNotes;
        Conditions = details.Conditions;
        Visibility = details.Visibility;
    }

    private void ReplaceCompanions(IReadOnlyCollection<Guid> userIds)
    {
        HashSet<Guid> wanted = [.. userIds.Where(userId => userId != UserId)];

        _companions.RemoveAll(companion => !wanted.Contains(companion.UserId));
        wanted.ExceptWith(_companions.Select(companion => companion.UserId));
        _companions.AddRange(wanted.Select(AscentCompanion.Of));
    }

    private void Moderate(ModerationStatus status)
    {
        if (ModerationStatus == status)
        {
            return;
        }

        ModerationStatus = status;
        RaiseUpdated();
    }

    private Result ModeratePhoto(Guid photoId, ModerationStatus status)
    {
        AscentPhoto? photo = _photos.Find(candidate => candidate.Id == photoId);

        if (photo is null)
        {
            return Result.Failure(AscentErrors.PhotoNotFound(photoId));
        }

        photo.Moderate(status);

        return Result.Success();
    }

    private void RaiseUpdated() =>
        Raise(new AscentUpdatedDomainEvent(
            Id, UserId, Peak.PeakId, AscentDate, Visibility.ToString(), ModerationStatus.ToString(), CompanionIds));

    private void Reindex()
    {
        short position = 0;

        foreach (AscentPhoto photo in _photos.OrderBy(photo => photo.Position))
        {
            photo.MoveTo(position++);
        }
    }
}
