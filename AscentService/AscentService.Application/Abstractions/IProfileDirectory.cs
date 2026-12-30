using AscentService.Domain.Ascents;
using Common.Domain.Results;

namespace AscentService.Application.Abstractions;

public interface IProfileDirectory
{
    Task<Result<OwnerProfileExposure>> GetExposureAsync(Guid userId, CancellationToken cancellationToken);
}
