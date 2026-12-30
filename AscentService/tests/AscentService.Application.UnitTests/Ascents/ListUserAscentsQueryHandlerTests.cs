using AscentService.Application.Abstractions;
using AscentService.Application.Ascents.Access;
using AscentService.Application.Ascents.ListMyAscents;
using AscentService.Application.Ascents.ListUserAscents;
using AscentService.Application.UnitTests.TestData;
using AscentService.Domain.Ascents;
using Common.Application.Pagination;
using Common.Domain.Results;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace AscentService.Application.UnitTests.Ascents;

public sealed class ListUserAscentsQueryHandlerTests
{
    private static readonly PageRequest FirstPage = new(1, 20);

    private readonly IAscentReader _ascentReader = Substitute.For<IAscentReader>();
    private readonly IProfileDirectory _profileDirectory = Substitute.For<IProfileDirectory>();
    private readonly IRelationshipDirectory _relationshipDirectory = Substitute.For<IRelationshipDirectory>();

    private readonly ListUserAscentsQueryHandler _handler;

    public ListUserAscentsQueryHandlerTests()
    {
        _ascentReader.ListVisibleByUserAsync(Arg.Any<UserAscentsFilter>(), Arg.Any<PageRequest>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResult<AscentSummaryRow>([], 1, 20, 0));
        GivenTheRelationshipIs(OwnerRelationship.None);

        _handler = new ListUserAscentsQueryHandler(
            _ascentReader,
            new ProfileListing(new AudienceResolver(_relationshipDirectory), _profileDirectory),
            new CompanionAccess(_relationshipDirectory, Substitute.For<IConfirmedUserDirectory>(), Substitute.For<IDeletedUserDirectory>()),
            AscentFactory.PhotoUrlSigner());
    }

    [Fact]
    public async Task Handle_WhenAStrangerReadsAPublicProfile_ListsOnlyThePublicAscents()
    {
        GivenTheProfileIs(isPublic: true);

        await _handler.Handle(QueryBy(AscentFactory.OtherUserId), CancellationToken.None);

        await ThenTheReaderListed(AscentVisibility.Public);
    }

    [Fact]
    public async Task Handle_WhenAFollowerReadsAPrivateProfile_AddsTheFollowersOnlyAscents()
    {
        GivenTheProfileIs(isPublic: false);
        GivenTheRelationshipIs(new OwnerRelationship(Follows: true, Blocked: false));

        Result<PagedResult<AscentSummaryResponse>> result =
            await _handler.Handle(QueryBy(AscentFactory.OtherUserId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await ThenTheReaderListed(AscentVisibility.Public, AscentVisibility.FollowersOnly);
    }

    [Fact]
    public async Task Handle_WhenAFollowerReadsAHiddenProfile_ReturnsProfileNotVisible()
    {
        _profileDirectory.GetExposureAsync(AscentFactory.OwnerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(OwnerProfileExposure.NotVisible));
        GivenTheRelationshipIs(new OwnerRelationship(Follows: true, Blocked: false));

        Result<PagedResult<AscentSummaryResponse>> result =
            await _handler.Handle(QueryBy(AscentFactory.OtherUserId), CancellationToken.None);

        result.Error.Should().Be(AscentErrors.ProfileNotVisible(AscentFactory.OwnerId));
    }

    [Fact]
    public async Task Handle_WhenABlockedUserReadsAPublicProfile_ReturnsProfileNotVisible()
    {
        GivenTheProfileIs(isPublic: true);
        GivenTheRelationshipIs(new OwnerRelationship(Follows: false, Blocked: true));

        Result<PagedResult<AscentSummaryResponse>> result =
            await _handler.Handle(QueryBy(AscentFactory.OtherUserId), CancellationToken.None);

        result.Error.Should().Be(AscentErrors.ProfileNotVisible(AscentFactory.OwnerId));
        await _ascentReader.DidNotReceive().ListVisibleByUserAsync(
            Arg.Any<UserAscentsFilter>(), Arg.Any<PageRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenTheProfileIsPrivateAndTheRequesterIsAStranger_ReturnsProfileNotVisible()
    {
        GivenTheProfileIs(isPublic: false);

        Result<PagedResult<AscentSummaryResponse>> result =
            await _handler.Handle(QueryBy(AscentFactory.OtherUserId), CancellationToken.None);

        result.Error.Should().Be(AscentErrors.ProfileNotVisible(AscentFactory.OwnerId));
    }

    [Fact]
    public async Task Handle_WhenTheProfileIsPrivateAndTheRequesterIsAnonymous_ReturnsProfileNotVisible()
    {
        GivenTheProfileIs(isPublic: false);

        Result<PagedResult<AscentSummaryResponse>> result =
            await _handler.Handle(QueryBy(null), CancellationToken.None);

        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task Handle_WhenTheRequesterIsAnonymous_NeverAsksSocial()
    {
        GivenTheProfileIs(isPublic: true);

        await _handler.Handle(QueryBy(null), CancellationToken.None);

        await _relationshipDirectory.DidNotReceive()
            .GetAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenTheRequesterIsTheOwner_KeepsTheVisitorViewWithoutAnyCall()
    {
        GivenTheProfileIs(isPublic: false);

        Result<PagedResult<AscentSummaryResponse>> result =
            await _handler.Handle(QueryBy(AscentFactory.OwnerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await ThenTheReaderListed(AscentVisibility.Public);
        await _profileDirectory.DidNotReceive().GetExposureAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _relationshipDirectory.DidNotReceive()
            .GetAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenSocialIsDown_TreatsTheRequesterAsAStranger()
    {
        GivenTheProfileIs(isPublic: true);
        _relationshipDirectory.GetAsync(Arg.Any<Guid>(), AscentFactory.OwnerId, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<OwnerRelationship>(AscentErrors.RelationshipDirectoryUnavailable));

        Result<PagedResult<AscentSummaryResponse>> result =
            await _handler.Handle(QueryBy(AscentFactory.OtherUserId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await ThenTheReaderListed(AscentVisibility.Public);
    }

    [Fact]
    public async Task Handle_WithAPageSizeOverTheLimit_ReturnsSizeOutOfRange()
    {
        ListUserAscentsQuery query = new(AscentFactory.OwnerId, AscentFactory.OwnerId, new PageRequest(1, 101));

        Result<PagedResult<AscentSummaryResponse>> result = await _handler.Handle(query, CancellationToken.None);

        result.Error.Should().Be(PaginationErrors.SizeOutOfRange);
    }

    [Fact]
    public async Task Handle_WhenTheProfileDirectoryIsDown_HidesTheProfile()
    {
        _profileDirectory.GetExposureAsync(AscentFactory.OwnerId, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<OwnerProfileExposure>(AscentErrors.ProfileDirectoryUnavailable));

        Result<PagedResult<AscentSummaryResponse>> result =
            await _handler.Handle(QueryBy(null), CancellationToken.None);

        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    private static ListUserAscentsQuery QueryBy(Guid? requesterId) =>
        new(AscentFactory.OwnerId, requesterId, FirstPage);

    private async Task ThenTheReaderListed(params AscentVisibility[] visibilities) =>
        await _ascentReader.Received(1).ListVisibleByUserAsync(
            Arg.Is<UserAscentsFilter>(filter => Lists(filter, visibilities)),
            FirstPage,
            Arg.Any<CancellationToken>());

    private static bool Lists(UserAscentsFilter? filter, AscentVisibility[] visibilities) =>
        filter is not null
        && filter.UserId == AscentFactory.OwnerId
        && filter.Visibilities.Count == visibilities.Length
        && visibilities.All(filter.Visibilities.Contains);

    private void GivenTheProfileIs(bool isPublic) =>
        _profileDirectory.GetExposureAsync(AscentFactory.OwnerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(isPublic ? OwnerProfileExposure.Public : OwnerProfileExposure.Private));

    private void GivenTheRelationshipIs(OwnerRelationship relationship) =>
        _relationshipDirectory.GetAsync(Arg.Any<Guid>(), AscentFactory.OwnerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(relationship));
}
