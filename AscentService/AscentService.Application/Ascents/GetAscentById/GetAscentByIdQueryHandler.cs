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

        AscentAudience audience =
            await audienceResolver.ResolveAsync(ascent.UserId, query.RequesterId, cancellationToken);
        Result access = await EnsureVisibleAsync(ascent, audience, cancellationToken);

        return access.IsSuccess
            ? ascent.ToResponse(photoUrlSigner)
            : Result.Failure<AscentResponse>(access.Error);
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

        if (!ascent.RequiresPublicProfileFor(audience))
        {
            return Result.Success();
        }

        Result<bool> profileIsPublic = await profileDirectory.IsProfilePublicAsync(ascent.UserId, cancellationToken);

        return profileIsPublic.IsSuccess && profileIsPublic.Value
            ? Result.Success()
            : Result.Failure(AscentErrors.NotFound(ascent.Id));
    }
}
