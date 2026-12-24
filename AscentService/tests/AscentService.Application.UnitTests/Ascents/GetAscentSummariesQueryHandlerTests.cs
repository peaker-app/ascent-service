using AscentService.Application.Abstractions;
using AscentService.Application.Ascents.Access;
using AscentService.Application.Ascents.GetAscentSummaries;
using AscentService.Application.UnitTests.TestData;
using AscentService.Domain.Ascents;
using Common.Domain.Results;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace AscentService.Application.UnitTests.Ascents;

public sealed class GetAscentSummariesQueryHandlerTests
{
    private static readonly Guid ThirdOwnerId = Guid.Parse("0198f000-0000-7000-8000-000000000003");

    private readonly IAscentReader _ascentReader = Substitute.For<IAscentReader>();
    private readonly IProfileDirectory _profileDirectory = Substitute.For<IProfileDirectory>();
    private readonly IRelationshipDirectory _relationshipDirectory = Substitute.For<IRelationshipDirectory>();

    private readonly GetAscentSummariesQueryHandler _handler;

    public GetAscentSummariesQueryHandlerTests()
    {
        _profileDirectory.GetExposureAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(Result.Success(OwnerProfileExposure.Public));
        GivenRelationships(new Dictionary<Guid, OwnerRelationship>());
        _handler = new GetAscentSummariesQueryHandler(
            _ascentReader,
            new SummaryVisibility(new AudienceResolver(_relationshipDirectory), _profileDirectory),
            AscentFactory.PhotoUrlSigner());
    }

    [Fact]
    public async Task Handle_WithMoreThanAHundredIds_ReturnsSummaryTooManyIds()
    {
        Guid[] ids = [.. Enumerable.Range(0, 101).Select(_ => Guid.CreateVersion7())];

        Result<IReadOnlyList<AscentFeedSummaryResponse>> result = await Handle(ids, AscentFactory.OtherUserId);

        result.Error.Should().Be(AscentErrors.SummaryTooManyIds);
    }

    [Fact]
    public async Task Handle_WithoutIds_ReturnsAnEmptyListWithoutReading()
    {
        Result<IReadOnlyList<AscentFeedSummaryResponse>> result = await Handle([], AscentFactory.OtherUserId);

        result.Value.Should().BeEmpty();
        await _ascentReader.DidNotReceive()
            .ListFeedSummariesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ForAFollower_KeepsFollowersOnlyAndDropsPrivate()
    {
        AscentFeedSummaryRow[] rows =
        [
            Row(AscentFactory.OwnerId, AscentVisibility.Public),
            Row(AscentFactory.OwnerId, AscentVisibility.FollowersOnly),
            Row(AscentFactory.OwnerId, AscentVisibility.Private)
        ];
        GivenRows(rows);
        GivenRelationships(new() { [AscentFactory.OwnerId] = new OwnerRelationship(true, false) });

        Result<IReadOnlyList<AscentFeedSummaryResponse>> result = await Handle(Ids(rows), AscentFactory.OtherUserId);

        result.Value.Select(item => item.Visibility).Should().BeEquivalentTo("Public", "FollowersOnly");
    }

    [Fact]
    public async Task Handle_ManyOwners_AskSocialOnceInBatch()
    {
        AscentFeedSummaryRow[] rows =
            [Row(AscentFactory.OwnerId, AscentVisibility.Public), Row(ThirdOwnerId, AscentVisibility.Public)];
        GivenRows(rows);

        await Handle(Ids(rows), AscentFactory.OtherUserId);

        await _relationshipDirectory.Received(1).FindManyAsync(
            AscentFactory.OtherUserId,
            Arg.Is<IReadOnlyCollection<Guid>>(owners => owners != null && owners.Count == 2),
            Arg.Any<CancellationToken>());
        await _relationshipDirectory.DidNotReceive()
            .GetAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ForABlockedUser_DropsEverythingOfThatOwner()
    {
        AscentFeedSummaryRow[] rows = [Row(AscentFactory.OwnerId, AscentVisibility.Public)];
        GivenRows(rows);
        GivenRelationships(new() { [AscentFactory.OwnerId] = new OwnerRelationship(false, true) });

        Result<IReadOnlyList<AscentFeedSummaryResponse>> result = await Handle(Ids(rows), AscentFactory.OtherUserId);

        result.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ForAStrangerOfAPrivateProfile_DropsThePublicAscent()
    {
        AscentFeedSummaryRow[] rows = [Row(AscentFactory.OwnerId, AscentVisibility.Public)];
        GivenRows(rows);
        _profileDirectory.GetExposureAsync(AscentFactory.OwnerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(OwnerProfileExposure.Private));

        Result<IReadOnlyList<AscentFeedSummaryResponse>> result = await Handle(Ids(rows), AscentFactory.OtherUserId);

        result.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_WhenSocialIsDown_TreatsEveryOwnerAsAStranger()
    {
        AscentFeedSummaryRow[] rows =
            [Row(AscentFactory.OwnerId, AscentVisibility.Public), Row(AscentFactory.OwnerId, AscentVisibility.FollowersOnly)];
        GivenRows(rows);
        _relationshipDirectory.FindManyAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<IReadOnlyDictionary<Guid, OwnerRelationship>>(AscentErrors.RelationshipDirectoryUnavailable));

        Result<IReadOnlyList<AscentFeedSummaryResponse>> result = await Handle(Ids(rows), AscentFactory.OtherUserId);

        result.Value.Select(item => item.Visibility).Should().Equal("Public");
    }

    [Fact]
    public async Task Handle_ForTheOwner_KeepsEverythingWithoutAskingSocial()
    {
        AscentFeedSummaryRow[] rows =
            [Row(AscentFactory.OwnerId, AscentVisibility.Private), Row(AscentFactory.OwnerId, AscentVisibility.FollowersOnly)];
        GivenRows(rows);

        Result<IReadOnlyList<AscentFeedSummaryResponse>> result = await Handle(Ids(rows), AscentFactory.OwnerId);

        result.Value.Should().HaveCount(2);
        await _relationshipDirectory.DidNotReceive().FindManyAsync(
            Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ForAnAnonymousVisitor_KeepsOnlyPublicAscentsOfPublicProfiles()
    {
        AscentFeedSummaryRow[] rows =
            [Row(AscentFactory.OwnerId, AscentVisibility.Public), Row(AscentFactory.OwnerId, AscentVisibility.FollowersOnly)];
        GivenRows(rows);

        Result<IReadOnlyList<AscentFeedSummaryResponse>> result = await Handle(Ids(rows), null);

        result.Value.Select(item => item.Visibility).Should().Equal("Public");
    }

    private Task<Result<IReadOnlyList<AscentFeedSummaryResponse>>> Handle(Guid[] ids, Guid? requesterId) =>
        _handler.Handle(new GetAscentSummariesQuery(ids, requesterId), CancellationToken.None);

    private static AscentFeedSummaryRow Row(Guid ownerId, AscentVisibility visibility) =>
        new(Guid.CreateVersion7(), ownerId, Guid.CreateVersion7(), "Aneto", 3404, new DateOnly(2026, 7, 1), visibility, null);

    private static Guid[] Ids(IEnumerable<AscentFeedSummaryRow> rows) => [.. rows.Select(row => row.Id)];

    private void GivenRows(IReadOnlyList<AscentFeedSummaryRow> rows) =>
        _ascentReader.ListFeedSummariesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(rows);

    private void GivenRelationships(Dictionary<Guid, OwnerRelationship> relationships) =>
        _relationshipDirectory.FindManyAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyDictionary<Guid, OwnerRelationship>>(relationships));
}
