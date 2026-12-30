using AscentService.Application.Abstractions;
using AscentService.Application.Ascents.Access;
using AscentService.Application.Ascents.Mappings;
using AscentService.Domain.Ascents;
using Common.Application.Messaging;
using Common.Domain.Results;

namespace AscentService.Application.Ascents.GetAscentById;

internal sealed class GetAscentByIdQueryHandler(
    IAscentRepository ascentRepository,
    AudienceResolver audienceResolver,
    CompanionAccess companionAccess,
    IProfileDirectory profileDirectory,
    IPhotoUrlSigner photoUrlSigner) : IQueryHandler<GetAscentByIdQuery, AscentResponse>
{
    public async Task<Result<AscentResponse>> Handle(
        GetAscentByIdQuery query,
        CancellationToken cancellationToken)
    {
        Ascent? ascent = await ascentRepository.GetByIdAsync(query.AscentId, cancellationToken);

        if (ascent is null || ascent.IsPrivateFor(query.RequesterId))
        {
            return Result.Failure<AscentResponse>(AscentErrors.NotFound(query.AscentId));
        }

        AscentAudience audience = ascent.WithCompanionAccess(
            await audienceResolver.ResolveAsync(ascent.UserId, query.RequesterId, cancellationToken),
            query.RequesterId);
        Result access = await EnsureVisibleAsync(ascent, audience, cancellationToken);

        if (access.IsFailure)
        {
            return Result.Failure<AscentResponse>(access.Error);
        }

        IReadOnlySet<Guid> companions =
            await companionAccess.VisibleAsync(ascent.UserId, ascent.CompanionIds, cancellationToken);

        return ascent.ToResponse(photoUrlSigner, audience, companions);
    }

    private async Task<Result> EnsureVisibleAsync(
        Ascent ascent,
        AscentAudience audience,
        CancellationToken cancellationToken)
    {
        if (!ascent.IsVisibleTo(audience))
        {
            return Result.Failure(AscentErrors.NotFound(ascent.Id));
        }

        if (!ascent.RequiresOwnerProfileFor(audience))
        {
            return Result.Success();
        }

        Result<OwnerProfileExposure> exposure = await profileDirectory.GetExposureAsync(ascent.UserId, cancellationToken);

        return exposure.IsSuccess && ascent.IsAllowedBy(exposure.Value, audience)
            ? Result.Success()
            : Result.Failure(AscentErrors.NotFound(ascent.Id));
    }
}
