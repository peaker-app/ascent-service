using AscentService.Application.Abstractions;
using AscentService.Application.Ascents.Access;
using AscentService.Application.Ascents.GetAscentById;
using AscentService.Application.UnitTests.TestData;
using AscentService.Domain.Ascents;
using Common.Domain.Results;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace AscentService.Application.UnitTests.Ascents;

public sealed class GetAscentByIdQueryHandlerTests
{
    private readonly IAscentRepository _ascentRepository = Substitute.For<IAscentRepository>();
    private readonly IProfileDirectory _profileDirectory = Substitute.For<IProfileDirectory>();
    private readonly IRelationshipDirectory _relationshipDirectory = Substitute.For<IRelationshipDirectory>();

    private readonly GetAscentByIdQueryHandler _handler;

    public GetAscentByIdQueryHandlerTests()
    {
        GivenTheRelationshipIs(OwnerRelationship.None);
        _handler = new GetAscentByIdQueryHandler(
            _ascentRepository,
            new AudienceResolver(_relationshipDirectory),
            new CompanionAccess(_relationshipDirectory, Substitute.For<IConfirmedUserDirectory>(), Substitute.For<IDeletedUserDirectory>()),
            _profileDirectory,
            AscentFactory.PhotoUrlSigner());
    }

    [Fact]
    public async Task Handle_WhenTheOwnerReadsTheirOwnPrivateAscent_ReturnsIt()
    {
        Ascent ascent = GivenAnExistingAscent(AscentVisibility.Private);

        Result<AscentResponse> result = await ReadAs(ascent, AscentFactory.OwnerId);

        result.Value.Id.Should().Be(ascent.Id);
    }

    [Fact]
    public async Task Handle_WhenTheOwnerReadsTheirOwnAscent_NeverAsksEitherDirectory()
    {
        Ascent ascent = GivenAnExistingAscent(AscentVisibility.FollowersOnly);

        await ReadAs(ascent, AscentFactory.OwnerId);

        await _profileDirectory.DidNotReceive().GetExposureAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _relationshipDirectory.DidNotReceive()
            .GetAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WithAnUnknownAscent_ReturnsNotFound()
    {
        Guid unknownId = Guid.CreateVersion7();
        _ascentRepository.GetByIdAsync(unknownId, Arg.Any<CancellationToken>()).Returns((Ascent?)null);

        Result<AscentResponse> result = await _handler.Handle(
            new GetAscentByIdQuery(unknownId, AscentFactory.OwnerId), CancellationToken.None);

        result.Error.Should().Be(AscentErrors.NotFound(unknownId));
    }

    [Fact]
    public async Task Handle_WhenAnotherUserReadsAPrivateAscent_ReturnsNotFoundWithoutAskingSocial()
    {
        Ascent ascent = GivenAnExistingAscent(AscentVisibility.Private);

        Result<AscentResponse> result = await ReadAs(ascent, AscentFactory.OtherUserId);

        result.Error.Should().Be(AscentErrors.NotFound(ascent.Id));
        await _relationshipDirectory.DidNotReceive()
            .GetAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenAnAnonymousVisitorReadsAPublicAscentOfAPublicProfile_ReturnsIt()
    {
        Ascent ascent = GivenAnExistingAscent();
        GivenTheOwnerProfileIs(isPublic: true);

        Result<AscentResponse> result = await ReadAs(ascent, null);

        result.Value.Id.Should().Be(ascent.Id);
    }

    [Fact]
    public async Task Handle_WhenAnAnonymousVisitorReadsAPublicAscentOfAPrivateProfile_ReturnsNotFound()
    {
        Ascent ascent = GivenAnExistingAscent();
        GivenTheOwnerProfileIs(isPublic: false);

        Result<AscentResponse> result = await ReadAs(ascent, null);

        result.Error.Should().Be(AscentErrors.NotFound(ascent.Id));
    }

    [Fact]
    public async Task Handle_WhenAnAnonymousVisitorReadsAFollowersOnlyAscent_ReturnsNotFoundWithoutAnyCall()
    {
        Ascent ascent = GivenAnExistingAscent(AscentVisibility.FollowersOnly);

        Result<AscentResponse> result = await ReadAs(ascent, null);

        result.Error.Should().Be(AscentErrors.NotFound(ascent.Id));
        await _profileDirectory.DidNotReceive().GetExposureAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _relationshipDirectory.DidNotReceive()
            .GetAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenAStrangerReadsAPublicAscentOfAPublicProfile_ReturnsIt()
    {
        Ascent ascent = GivenAnExistingAscent();
        GivenTheOwnerProfileIs(isPublic: true);

        Result<AscentResponse> result = await ReadAs(ascent, AscentFactory.OtherUserId);

        result.Value.UserId.Should().Be(AscentFactory.OwnerId);
    }

    [Fact]
    public async Task Handle_WhenAStrangerReadsAFollowersOnlyAscent_ReturnsNotFound()
    {
        Ascent ascent = GivenAnExistingAscent(AscentVisibility.FollowersOnly);
        GivenTheOwnerProfileIs(isPublic: true);

        Result<AscentResponse> result = await ReadAs(ascent, AscentFactory.OtherUserId);

        result.Error.Should().Be(AscentErrors.NotFound(ascent.Id));
    }

    [Theory]
    [InlineData(AscentVisibility.Public)]
    [InlineData(AscentVisibility.FollowersOnly)]
    public async Task Handle_WhenAFollowerReadsAnAscentOfAPrivateProfile_ReturnsIt(AscentVisibility visibility)
    {
        Ascent ascent = GivenAnExistingAscent(visibility);
        GivenTheOwnerProfileIs(isPublic: false);
        GivenTheRelationshipIs(new OwnerRelationship(Follows: true, Blocked: false));

        Result<AscentResponse> result = await ReadAs(ascent, AscentFactory.OtherUserId);

        result.Value.Id.Should().Be(ascent.Id);
    }

    [Theory]
    [InlineData(AscentVisibility.Public)]
    [InlineData(AscentVisibility.FollowersOnly)]
    public async Task Handle_WhenTheOwnerProfileIsHidden_ReturnsNotFoundEvenToAFollower(AscentVisibility visibility)
    {
        Ascent ascent = GivenAnExistingAscent(visibility);
        _profileDirectory.GetExposureAsync(AscentFactory.OwnerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(OwnerProfileExposure.NotVisible));
        GivenTheRelationshipIs(new OwnerRelationship(Follows: true, Blocked: false));

        Result<AscentResponse> result = await ReadAs(ascent, AscentFactory.OtherUserId);

        result.Error.Should().Be(AscentErrors.NotFound(ascent.Id));
    }

    [Fact]
    public async Task Handle_WhenTheAscentIsHidden_ReturnsNotFoundToAFollower()
    {
        Ascent ascent = GivenAnExistingAscent(AscentVisibility.Public);
        ascent.Hide();
        GivenTheOwnerProfileIs(isPublic: true);
        GivenTheRelationshipIs(new OwnerRelationship(Follows: true, Blocked: false));

        Result<AscentResponse> result = await ReadAs(ascent, AscentFactory.OtherUserId);

        result.Error.Should().Be(AscentErrors.NotFound(ascent.Id));
    }

    [Fact]
    public async Task Handle_WhenTheOwnerReadsTheirHiddenAscent_ReturnsItMarked()
    {
        Ascent ascent = GivenAnExistingAscent(AscentVisibility.Public);
        ascent.Hide();

        Result<AscentResponse> result = await ReadAs(ascent, AscentFactory.OwnerId);

        result.Value.ModerationStatus.Should().Be("Hidden");
    }

    [Fact]
    public async Task Handle_WhenABlockedUserReadsAPublicAscentOfAPublicProfile_ReturnsNotFound()
    {
        Ascent ascent = GivenAnExistingAscent();
        GivenTheOwnerProfileIs(isPublic: true);
        GivenTheRelationshipIs(new OwnerRelationship(Follows: false, Blocked: true));

        Result<AscentResponse> result = await ReadAs(ascent, AscentFactory.OtherUserId);

        result.Error.Should().Be(AscentErrors.NotFound(ascent.Id));
    }

    [Fact]
    public async Task Handle_WhenSocialIsDown_HidesWhatOnlyAFollowerWouldSee()
    {
        Ascent ascent = GivenAnExistingAscent(AscentVisibility.FollowersOnly);
        GivenSocialIsDown();

        Result<AscentResponse> result = await ReadAs(ascent, AscentFactory.OtherUserId);

        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task Handle_WhenSocialIsDown_StillShowsWhatAnAnonymousVisitorWouldSee()
    {
        Ascent ascent = GivenAnExistingAscent();
        GivenTheOwnerProfileIs(isPublic: true);
        GivenSocialIsDown();

        Result<AscentResponse> result = await ReadAs(ascent, AscentFactory.OtherUserId);

        result.Value.Id.Should().Be(ascent.Id);
    }

    [Fact]
    public async Task Handle_WhenTheProfileDirectoryIsDown_HidesTheAscent()
    {
        Ascent ascent = GivenAnExistingAscent();
        _profileDirectory.GetExposureAsync(AscentFactory.OwnerId, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<OwnerProfileExposure>(AscentErrors.ProfileDirectoryUnavailable));

        Result<AscentResponse> result = await ReadAs(ascent, null);

        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    private Task<Result<AscentResponse>> ReadAs(Ascent ascent, Guid? requesterId) =>
        _handler.Handle(new GetAscentByIdQuery(ascent.Id, requesterId), CancellationToken.None);

    private Ascent GivenAnExistingAscent(AscentVisibility visibility = AscentVisibility.Public)
    {
        Ascent ascent = AscentFactory.Registered(visibility);
        _ascentRepository.GetByIdAsync(ascent.Id, Arg.Any<CancellationToken>()).Returns(ascent);

        return ascent;
    }

    private void GivenTheOwnerProfileIs(bool isPublic) =>
        _profileDirectory.GetExposureAsync(AscentFactory.OwnerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(isPublic ? OwnerProfileExposure.Public : OwnerProfileExposure.Private));

    private void GivenTheRelationshipIs(OwnerRelationship relationship) =>
        _relationshipDirectory.GetAsync(Arg.Any<Guid>(), AscentFactory.OwnerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(relationship));

    private void GivenSocialIsDown() =>
        _relationshipDirectory.GetAsync(Arg.Any<Guid>(), AscentFactory.OwnerId, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<OwnerRelationship>(AscentErrors.RelationshipDirectoryUnavailable));
}
