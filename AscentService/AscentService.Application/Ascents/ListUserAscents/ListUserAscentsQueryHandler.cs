using AscentService.Application.Abstractions;
using AscentService.Application.Ascents.Access;
using AscentService.Application.Ascents.ListMyAscents;
using AscentService.Application.Ascents.Mappings;
using AscentService.Domain.Ascents;
using Common.Application.Messaging;
using Common.Application.Pagination;
using Common.Domain.Results;

namespace AscentService.Application.Ascents.ListUserAscents;

internal sealed class ListUserAscentsQueryHandler(
    IAscentReader ascentReader,
    AudienceResolver audienceResolver,
    IProfileDirectory profileDirectory,
    IPhotoUrlSigner photoUrlSigner)
    : IQueryHandler<ListUserAscentsQuery, PagedResult<AscentSummaryResponse>>
{
    public async Task<Result<PagedResult<AscentSummaryResponse>>> Handle(
        ListUserAscentsQuery query,
        CancellationToken cancellationToken)
    {
        Result page = query.Page.Validate();

        if (page.IsFailure)
        {
            return Result.Failure<PagedResult<AscentSummaryResponse>>(page.Error);
        }

        AscentAudience audience =
            await audienceResolver.ResolveAsync(query.TargetUserId, query.RequesterId, cancellationToken);
        Result access = await EnsureListableAsync(query.TargetUserId, audience, cancellationToken);

        if (access.IsFailure)
        {
            return Result.Failure<PagedResult<AscentSummaryResponse>>(access.Error);
        }

        UserAscentsFilter filter = new(query.TargetUserId, AscentVisibilities.ListedFor(audience));

        return await ListAsync(filter, query.Page, cancellationToken);
    }

    private async Task<Result> EnsureListableAsync(
        Guid targetUserId,
        AscentAudience audience,
        CancellationToken cancellationToken)
    {
        if (audience is AscentAudience.Blocked)
        {
            return Result.Failure(AscentErrors.ProfileNotVisible(targetUserId));
        }

        if (audience is not AscentAudience.Stranger)
        {
            return Result.Success();
        }

        Result<bool> profileIsPublic = await profileDirectory.IsProfilePublicAsync(targetUserId, cancellationToken);

        return profileIsPublic.IsSuccess && profileIsPublic.Value
            ? Result.Success()
            : Result.Failure(AscentErrors.ProfileNotVisible(targetUserId));
    }

    private async Task<Result<PagedResult<AscentSummaryResponse>>> ListAsync(
        UserAscentsFilter filter,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        PagedResult<AscentSummaryRow> rows = await ascentReader.ListVisibleByUserAsync(filter, page, cancellationToken);

        return rows.ToResponse(photoUrlSigner);
    }
}
