using AscentService.Domain.Ascents;
using AscentService.Domain.Ascents.Events;
using AscentService.Domain.UnitTests.TestData;
using Common.Domain.Results;
using FluentAssertions;
using Xunit;

namespace AscentService.Domain.UnitTests.Ascents;

public sealed class AscentTests
{
    [Fact]
    public void Create_WithValidDraft_ReturnsAscent()
    {
        Result<Ascent> result = Ascent.Create(AscentMother.Draft(), AscentMother.Today);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Create_WithValidDraft_RaisesRegisteredEventCarryingTheDenormalisedPeak()
    {
        Ascent ascent = AscentMother.Registered();

        ascent.DomainEvents.OfType<AscentRegisteredDomainEvent>().Single()
            .Should().BeEquivalentTo(new
            {
                AscentMother.Aneto.PeakId,
                PeakName = AscentMother.Aneto.Name,
                PeakAltitudeMeters = AscentMother.Aneto.AltitudeMeters
            });
    }

    [Fact]
    public void Create_LeavesTheRegistrationInstantToTheOutbox()
    {
        Ascent ascent = AscentMother.Registered();

        ascent.DomainEvents.OfType<AscentRegisteredDomainEvent>().Single()
            .RegisteredAtUtc.Should().BeNull();
    }

    [Fact]
    public void Republish_CarriesTheOriginalRegistrationInstant()
    {
        Ascent ascent = AscentMother.Registered();
        ascent.ClearDomainEvents();

        ascent.Republish();

        ascent.DomainEvents.OfType<AscentRegisteredDomainEvent>().Single()
            .RegisteredAtUtc.Should().Be(ascent.CreatedAtUtc);
    }

    [Fact]
    public void Create_WithPrivateVisibility_RaisesRegisteredEventCarryingTheVisibility()
    {
        AscentDetails details = new(
            AscentMother.Today, null, null, AscentConditions.Unreported, AscentVisibility.Private);

        Ascent ascent = Ascent.Create(AscentMother.Draft(details), AscentMother.Today).Value;

        ascent.DomainEvents.OfType<AscentRegisteredDomainEvent>().Single()
            .Visibility.Should().Be(nameof(AscentVisibility.Private));
    }

    [Fact]
    public void Create_WithoutVisibility_DefaultsToPublic()
    {
        AscentDetails details = new(AscentMother.Today, null, null, AscentConditions.Unreported, default);

        Ascent ascent = Ascent.Create(AscentMother.Draft(details), AscentMother.Today).Value;

        ascent.Visibility.Should().Be(AscentVisibility.Public);
    }

    [Fact]
    public void Create_WithFutureDate_ReturnsDateInFuture()
    {
        AscentDetails details = AscentMother.Details(AscentMother.Today.AddDays(1));

        Result<Ascent> result = Ascent.Create(AscentMother.Draft(details), AscentMother.Today);

        result.Error.Should().Be(AscentErrors.DateInFuture);
    }

    [Fact]
    public void Create_WithDateBefore1900_ReturnsDateTooOld()
    {
        AscentDetails details = AscentMother.Details(new DateOnly(1899, 12, 31));

        Result<Ascent> result = Ascent.Create(AscentMother.Draft(details), AscentMother.Today);

        result.Error.Should().Be(AscentErrors.DateTooOld);
    }

    [Fact]
    public void Create_WithCompanionsOverTheLimit_ReturnsCompanionsTooLong()
    {
        AscentDetails details = AscentMother.Details(companions: new string('a', Ascent.MaxCompanionsLength + 1));

        Result<Ascent> result = Ascent.Create(AscentMother.Draft(details), AscentMother.Today);

        result.Error.Should().Be(AscentErrors.CompanionsTooLong);
    }

    [Fact]
    public void Create_WithRouteNotesOverTheLimit_ReturnsRouteNotesTooLong()
    {
        AscentDetails details = AscentMother.Details(routeNotes: new string('a', Ascent.MaxRouteNotesLength + 1));

        Result<Ascent> result = Ascent.Create(AscentMother.Draft(details), AscentMother.Today);

        result.Error.Should().Be(AscentErrors.RouteNotesTooLong);
    }

    [Fact]
    public void Amend_WithValidDetails_AppliesTheNewValues()
    {
        Ascent ascent = AscentMother.Registered();
        AscentDetails details = AscentMother.Details(
            ascentDate: AscentMother.Today.AddDays(-10),
            companions: "Marta y Julio",
            visibility: AscentVisibility.Private);

        ascent.Amend(details, AscentMother.Today);

        ascent.Should().BeEquivalentTo(new
        {
            AscentDate = AscentMother.Today.AddDays(-10),
            Companions = "Marta y Julio",
            Visibility = AscentVisibility.Private
        });
    }

    [Fact]
    public void Amend_WithFutureDate_ReturnsDateInFutureAndKeepsTheOriginalDate()
    {
        Ascent ascent = AscentMother.Registered();
        AscentDetails details = AscentMother.Details(AscentMother.Today.AddDays(1));

        Result result = ascent.Amend(details, AscentMother.Today);

        result.Error.Should().Be(AscentErrors.DateInFuture);
    }

    [Fact]
    public void Amend_WithValidDetails_RaisesUpdatedEvent()
    {
        Ascent ascent = AscentMother.Registered();

        ascent.Amend(AscentMother.Details(visibility: AscentVisibility.Private), AscentMother.Today);

        ascent.DomainEvents.OfType<AscentUpdatedDomainEvent>().Single()
            .Visibility.Should().Be(nameof(AscentVisibility.Private));
    }

    [Fact]
    public void SyncPeak_WithANewName_UpdatesTheDenormalisedSnapshot()
    {
        Ascent ascent = AscentMother.Registered();

        ascent.SyncPeak("Pico de Aneto", 3404);

        ascent.Peak.Name.Should().Be("Pico de Aneto");
    }

    [Fact]
    public void SyncPeak_WithTheSameData_LeavesTheSnapshotUntouched()
    {
        Ascent ascent = AscentMother.Registered();
        PeakSnapshot original = ascent.Peak;

        ascent.SyncPeak(AscentMother.Aneto.Name, AscentMother.Aneto.AltitudeMeters);

        ascent.Peak.Should().BeSameAs(original);
    }

    [Theory]
    [InlineData(AscentVisibility.Public, AscentAudience.Owner, true)]
    [InlineData(AscentVisibility.Public, AscentAudience.Follower, true)]
    [InlineData(AscentVisibility.Public, AscentAudience.Stranger, true)]
    [InlineData(AscentVisibility.Public, AscentAudience.Blocked, false)]
    [InlineData(AscentVisibility.FollowersOnly, AscentAudience.Owner, true)]
    [InlineData(AscentVisibility.FollowersOnly, AscentAudience.Follower, true)]
    [InlineData(AscentVisibility.FollowersOnly, AscentAudience.Stranger, false)]
    [InlineData(AscentVisibility.FollowersOnly, AscentAudience.Blocked, false)]
    [InlineData(AscentVisibility.Private, AscentAudience.Owner, true)]
    [InlineData(AscentVisibility.Private, AscentAudience.Follower, false)]
    [InlineData(AscentVisibility.Private, AscentAudience.Stranger, false)]
    [InlineData(AscentVisibility.Private, AscentAudience.Blocked, false)]
    public void IsVisibleTo_AppliesTheVisibilityTable(
        AscentVisibility visibility,
        AscentAudience audience,
        bool expected)
    {
        Ascent ascent = AscentMother.Registered(AscentMother.Details(visibility: visibility));

        ascent.IsVisibleTo(audience).Should().Be(expected);
    }

    [Theory]
    [InlineData(AscentVisibility.Public, AscentAudience.Stranger, true)]
    [InlineData(AscentVisibility.Public, AscentAudience.Follower, true)]
    [InlineData(AscentVisibility.Public, AscentAudience.Owner, false)]
    [InlineData(AscentVisibility.FollowersOnly, AscentAudience.Stranger, false)]
    [InlineData(AscentVisibility.FollowersOnly, AscentAudience.Follower, true)]
    [InlineData(AscentVisibility.Private, AscentAudience.Follower, false)]
    public void RequiresOwnerProfileFor_WhenTheOwnerProfileCanStillChangeTheAnswer(
        AscentVisibility visibility,
        AscentAudience audience,
        bool expected)
    {
        Ascent ascent = AscentMother.Registered(AscentMother.Details(visibility: visibility));

        ascent.RequiresOwnerProfileFor(audience).Should().Be(expected);
    }

    [Theory]
    [InlineData(AscentVisibility.Private, true)]
    [InlineData(AscentVisibility.FollowersOnly, false)]
    [InlineData(AscentVisibility.Public, false)]
    public void IsPrivateFor_AnotherUser_OnlyWhenPrivate(AscentVisibility visibility, bool expected)
    {
        Ascent ascent = AscentMother.Registered(AscentMother.Details(visibility: visibility));

        ascent.IsPrivateFor(Guid.CreateVersion7()).Should().Be(expected);
    }

    [Fact]
    public void IsPrivateFor_TheOwner_IsFalse()
    {
        Ascent ascent = AscentMother.Registered(AscentMother.Details(visibility: AscentVisibility.Private));

        ascent.IsPrivateFor(AscentMother.OwnerId).Should().BeFalse();
    }

    [Fact]
    public void MarkDeleted_WithPhotos_RaisesOnePhotoRemovedEventPerPhoto()
    {
        Ascent ascent = AscentMother.WithPhotos(3);

        ascent.MarkDeleted();

        ascent.DomainEvents.OfType<AscentPhotoRemovedDomainEvent>().Should().HaveCount(3);
    }

    [Fact]
    public void MarkDeleted_RaisesDeletedEvent()
    {
        Ascent ascent = AscentMother.Registered();

        ascent.MarkDeleted();

        ascent.DomainEvents.OfType<AscentDeletedDomainEvent>().Should().ContainSingle();
    }
}
