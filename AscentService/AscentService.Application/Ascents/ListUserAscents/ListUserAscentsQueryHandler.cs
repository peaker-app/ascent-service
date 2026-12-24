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
    ProfileListing profileListing,
    CompanionAccess companionAccess,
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

        Result<AscentAudience> audience =
            await profileListing.AudienceAsync(query.TargetUserId, query.RequesterId, cancellationToken);

        if (audience.IsFailure)
        {
            return Result.Failure<PagedResult<AscentSummaryResponse>>(audience.Error);
        }

        UserAscentsFilter filter = new(query.TargetUserId, AscentVisibilities.ListedFor(audience.Value));

        return await ListAsync(filter, query.Page, cancellationToken);
    }

    private async Task<Result<PagedResult<AscentSummaryResponse>>> ListAsync(
        UserAscentsFilter filter,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        PagedResult<AscentSummaryRow> rows = await ascentReader.ListVisibleByUserAsync(filter, page, cancellationToken);
        IReadOnlySet<Guid> companions = await companionAccess.VisibleAsync(
            filter.UserId, [.. rows.Items.SelectMany(row => row.Companions)], cancellationToken);

        return rows.ToResponse(photoUrlSigner, companions);
    }
}
