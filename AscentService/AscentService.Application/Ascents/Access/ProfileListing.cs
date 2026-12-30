using AscentService.Application.Abstractions;
using AscentService.Domain.Ascents;
using Common.Domain.Results;

namespace AscentService.Application.Ascents.Access;

internal sealed class ProfileListing(AudienceResolver audienceResolver, IProfileDirectory profileDirectory)
{
    public async Task<Result<AscentAudience>> AudienceAsync(
        Guid targetUserId,
        Guid? requesterId,
        CancellationToken cancellationToken)
    {
        AscentAudience audience = await audienceResolver.ResolveAsync(targetUserId, requesterId, cancellationToken);

        if (audience is AscentAudience.Blocked)
        {
            return Result.Failure<AscentAudience>(AscentErrors.ProfileNotVisible(targetUserId));
        }

        if (audience is AscentAudience.Owner)
        {
            return audience;
        }

        Result<OwnerProfileExposure> exposure = await profileDirectory.GetExposureAsync(targetUserId, cancellationToken);

        return exposure.IsSuccess && AscentVisibilities.IsAllowedBy(exposure.Value, AscentVisibility.Public, audience)
            ? audience
            : Result.Failure<AscentAudience>(AscentErrors.ProfileNotVisible(targetUserId));
    }
}
