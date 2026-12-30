using AscentService.Domain.Ascents;
using AscentService.Domain.Ascents.Events;
using AscentService.Domain.UnitTests.TestData;
using Common.Domain.Results;
using FluentAssertions;
using Xunit;

namespace AscentService.Domain.UnitTests.Ascents;

public sealed class AscentCompanionTests
{
    private static readonly Guid Luis = Guid.Parse("0198f000-0000-7000-8000-0000000000b1");
    private static readonly Guid Ana = Guid.Parse("0198f000-0000-7000-8000-0000000000b2");

    [Fact]
    public void Create_WithCompanions_TagsThemOnceWithoutTheOwnerAndAnnouncesThem()
    {
        Result<Ascent> ascent = Ascent.Create(Draft([Luis, Ana, Luis, AscentMother.OwnerId]), AscentMother.Today);

        ascent.Value.CompanionIds.Should().BeEquivalentTo([Luis, Ana]);
        ascent.Value.DomainEvents.OfType<AscentRegisteredDomainEvent>().Single()
            .CompanionIds.Should().BeEquivalentTo([Luis, Ana]);
    }

    [Fact]
    public void Create_WithMoreThanTheMaximum_FailsWithTooManyCompanions()
    {
        Guid[] eleven = [.. Enumerable.Range(0, Ascent.MaxCompanions + 1).Select(_ => Guid.NewGuid())];

        Result<Ascent> ascent = Ascent.Create(Draft(eleven), AscentMother.Today);

        ascent.Error.Should().Be(AscentErrors.TooManyCompanions);
    }

    [Fact]
    public void Create_PrivateWithCompanions_FailsBecauseTagsNeedAnAudience()
    {
        Result<Ascent> ascent = Ascent.Create(
            Draft([Luis], AscentMother.Details(visibility: AscentVisibility.Private)), AscentMother.Today);

        ascent.Error.Should().Be(AscentErrors.CompanionsRequirePublicAudience);
    }

    [Fact]
    public void Amend_WithoutCompanions_KeepsTheCurrentTags()
    {
        Ascent ascent = Tagged(Luis);

        ascent.Amend(AscentMother.Details(routeNotes: "Corregidas"), AscentMother.Today).IsSuccess.Should().BeTrue();

        ascent.CompanionIds.Should().Equal(Luis);
    }

    [Fact]
    public void Amend_WithCompanions_ReplacesTheListAndAnnouncesIt()
    {
        Ascent ascent = Tagged(Luis);

        ascent.Amend(AscentMother.Details(), AscentMother.Today, [Ana]);

        ascent.CompanionIds.Should().Equal(Ana);
        ascent.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<AscentUpdatedDomainEvent>()
            .Which.CompanionIds.Should().Equal(Ana);
    }

    [Fact]
    public void Amend_ToPrivateKeepingTags_Fails()
    {
        Ascent ascent = Tagged(Luis);

        Result amendment = ascent.Amend(AscentMother.Details(visibility: AscentVisibility.Private), AscentMother.Today);

        amendment.Error.Should().Be(AscentErrors.CompanionsRequirePublicAudience);
        ascent.Visibility.Should().Be(AscentVisibility.Public);
    }

    [Fact]
    public void RemoveCompanion_ATaggedUser_DropsTheTagAndAnnouncesIt()
    {
        Ascent ascent = Tagged(Luis, Ana);

        ascent.RemoveCompanion(Luis);

        ascent.IsCompanion(Luis).Should().BeFalse();
        ascent.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<AscentUpdatedDomainEvent>()
            .Which.CompanionIds.Should().Equal(Ana);
    }

    [Fact]
    public void RemoveCompanion_SomeoneNotTagged_AnnouncesNothing()
    {
        Ascent ascent = Tagged(Luis);

        ascent.RemoveCompanion(Ana);

        ascent.DomainEvents.Should().BeEmpty();
    }

    [Theory]
    [InlineData(AscentAudience.Stranger, AscentAudience.Follower)]
    [InlineData(AscentAudience.Blocked, AscentAudience.Blocked)]
    [InlineData(AscentAudience.Follower, AscentAudience.Follower)]
    public void WithCompanionAccess_ForATaggedViewer_SeesItAsAFollowerUnlessBlocked(
        AscentAudience resolved,
        AscentAudience expected)
    {
        Tagged(Luis).WithCompanionAccess(resolved, Luis).Should().Be(expected);
    }

    [Fact]
    public void WithCompanionAccess_ForSomeoneNotTagged_KeepsTheResolvedAudience()
    {
        Tagged(Luis).WithCompanionAccess(AscentAudience.Stranger, Ana).Should().Be(AscentAudience.Stranger);
    }

    [Fact]
    public void Republish_CarriesTheCompanions()
    {
        Ascent ascent = Tagged(Luis);

        ascent.Republish();

        ascent.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<AscentRegisteredDomainEvent>()
            .Which.CompanionIds.Should().Equal(Luis);
    }

    private static AscentDraft Draft(IReadOnlyCollection<Guid> companions, AscentDetails? details = null) =>
        AscentMother.Draft(details) with { CompanionIds = companions };

    private static Ascent Tagged(params Guid[] companions)
    {
        Ascent ascent = Ascent.Create(Draft(companions), AscentMother.Today).Value;
        ascent.ClearDomainEvents();

        return ascent;
    }
}
