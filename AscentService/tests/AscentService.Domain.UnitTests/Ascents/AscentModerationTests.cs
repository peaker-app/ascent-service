using AscentService.Domain.Ascents;
using AscentService.Domain.Ascents.Events;
using AscentService.Domain.UnitTests.TestData;
using Common.Domain.Results;
using FluentAssertions;
using Xunit;

namespace AscentService.Domain.UnitTests.Ascents;

public sealed class AscentModerationTests
{
    [Fact]
    public void Hide_AVisibleAscent_MarksItAndAnnouncesTheChange()
    {
        Ascent ascent = Fresh();

        ascent.Hide();

        ascent.IsHidden.Should().BeTrue();
        ascent.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<AscentUpdatedDomainEvent>()
            .Which.ModerationStatus.Should().Be("Hidden");
    }

    [Fact]
    public void Hide_AnAlreadyHiddenAscent_DoesNotAnnounceAgain()
    {
        Ascent ascent = Fresh();
        ascent.Hide();
        ascent.ClearDomainEvents();

        ascent.Hide();

        ascent.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Restore_AHiddenAscent_MakesItVisibleAgain()
    {
        Ascent ascent = Fresh();
        ascent.Hide();
        ascent.ClearDomainEvents();

        ascent.Restore();

        ascent.IsHidden.Should().BeFalse();
        ascent.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<AscentUpdatedDomainEvent>()
            .Which.ModerationStatus.Should().Be("Visible");
    }

    [Fact]
    public void Amend_AHiddenAscent_KeepsItHidden()
    {
        Ascent ascent = Fresh();
        ascent.Hide();
        ascent.ClearDomainEvents();

        ascent.Amend(AscentMother.Details(visibility: AscentVisibility.Public), AscentMother.Today);

        ascent.IsHidden.Should().BeTrue();
        ascent.DomainEvents.OfType<AscentUpdatedDomainEvent>().Single().ModerationStatus.Should().Be("Hidden");
    }

    [Theory]
    [InlineData(AscentAudience.Follower)]
    [InlineData(AscentAudience.Stranger)]
    public void Hidden_IsInvisibleToEveryoneButItsOwner(AscentAudience audience)
    {
        Ascent ascent = Fresh();
        ascent.Hide();

        ascent.IsVisibleTo(audience).Should().BeFalse();
        ascent.IsVisibleTo(AscentAudience.Owner).Should().BeTrue();
        ascent.IsPrivateFor(Guid.CreateVersion7()).Should().BeTrue();
        ascent.IsPrivateFor(AscentMother.OwnerId).Should().BeFalse();
    }

    [Fact]
    public void Republish_CarriesTheModerationStatus()
    {
        Ascent ascent = Fresh();
        ascent.Hide();
        ascent.ClearDomainEvents();

        ascent.Republish();

        ascent.DomainEvents.OfType<AscentRegisteredDomainEvent>().Single().ModerationStatus.Should().Be("Hidden");
    }

    [Fact]
    public void HidePhoto_MarksOnlyThatPhotoAndKeepsItsSlot()
    {
        Ascent ascent = AscentMother.WithPhotos(2);
        AscentPhoto first = ascent.Photos.First();

        Result result = ascent.HidePhoto(first.Id);

        result.IsSuccess.Should().BeTrue();
        ascent.Photos.Should().HaveCount(2);
        ascent.Photos.Count(photo => photo.IsHidden).Should().Be(1);
        first.IsHidden.Should().BeTrue();
        ascent.RestorePhoto(first.Id);
        first.IsHidden.Should().BeFalse();
    }

    [Fact]
    public void HidePhoto_OfAnotherAscent_ReturnsPhotoNotFound()
    {
        Guid photoId = Guid.CreateVersion7();

        Fresh().HidePhoto(photoId).Error.Should().Be(AscentErrors.PhotoNotFound(photoId));
    }

    [Theory]
    [InlineData(OwnerProfileExposure.Public, AscentVisibility.Public, AscentAudience.Stranger, true)]
    [InlineData(OwnerProfileExposure.Private, AscentVisibility.Public, AscentAudience.Stranger, false)]
    [InlineData(OwnerProfileExposure.Private, AscentVisibility.Public, AscentAudience.Follower, true)]
    [InlineData(OwnerProfileExposure.NotVisible, AscentVisibility.FollowersOnly, AscentAudience.Follower, false)]
    [InlineData(OwnerProfileExposure.NotVisible, AscentVisibility.Public, AscentAudience.Stranger, false)]
    public void IsAllowedBy_AppliesTheOwnerProfile(
        OwnerProfileExposure exposure,
        AscentVisibility visibility,
        AscentAudience audience,
        bool expected)
    {
        AscentVisibilities.IsAllowedBy(exposure, visibility, audience).Should().Be(expected);
    }

    private static Ascent Fresh()
    {
        Ascent ascent = AscentMother.Registered();
        ascent.ClearDomainEvents();

        return ascent;
    }
}
