using AscentService.Application.Abstractions;
using AscentService.Domain.Ascents;
using Common.Domain.Results;

namespace AscentService.IntegrationTests.Fakes;

internal sealed class FakeProfileDirectory : IProfileDirectory
{
    private readonly HashSet<Guid> _privateProfiles = [];

    private readonly HashSet<Guid> _hiddenProfiles = [];

    private int _lookups;

    public bool IsDown { get; set; }

    public int Lookups => _lookups;

    public void MakePrivate(Guid userId) => _privateProfiles.Add(userId);

    public void Hide(Guid userId) => _hiddenProfiles.Add(userId);

    public void ResetLookups() => Interlocked.Exchange(ref _lookups, 0);

    public void Reset()
    {
        _privateProfiles.Clear();
        _hiddenProfiles.Clear();
        IsDown = false;
        ResetLookups();
    }

    public Task<Result<OwnerProfileExposure>> GetExposureAsync(Guid userId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _lookups);

        return Task.FromResult(IsDown
            ? Result.Failure<OwnerProfileExposure>(AscentErrors.ProfileDirectoryUnavailable)
            : Result.Success(ExposureOf(userId)));
    }

    private OwnerProfileExposure ExposureOf(Guid userId)
    {
        if (_hiddenProfiles.Contains(userId))
        {
            return OwnerProfileExposure.NotVisible;
        }

        return _privateProfiles.Contains(userId) ? OwnerProfileExposure.Private : OwnerProfileExposure.Public;
    }
}
