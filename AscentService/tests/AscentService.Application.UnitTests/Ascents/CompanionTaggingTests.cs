using AscentService.Application.Abstractions;
using AscentService.Application.Ascents.Access;
using AscentService.Application.Ascents.RegisterAscent;
using AscentService.Application.Ascents.RemoveMyCompanionTag;
using AscentService.Application.Ascents.UpdateAscent;
using AscentService.Application.UnitTests.TestData;
using AscentService.Domain.Ascents;
using Common.Application.Abstractions;
using Common.Domain.Results;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace AscentService.Application.UnitTests.Ascents;

public sealed class CompanionTaggingTests
{
    private static readonly Guid Luis = Guid.Parse("0198f000-0000-7000-8000-0000000000b1");
    private static readonly Guid Ana = Guid.Parse("0198f000-0000-7000-8000-0000000000b2");
    private static readonly Guid Blocker = Guid.Parse("0198f000-0000-7000-8000-0000000000b3");
    private static readonly Guid Unconfirmed = Guid.Parse("0198f000-0000-7000-8000-0000000000b4");

    private readonly IAscentRepository _ascentRepository = Substitute.For<IAscentRepository>();
    private readonly IPeakCatalog _peakCatalog = Substitute.For<IPeakCatalog>();
    private readonly IConfirmedUserDirectory _confirmedUserDirectory = Substitute.For<IConfirmedUserDirectory>();
    private readonly IDeletedUserDirectory _deletedUserDirectory = Substitute.For<IDeletedUserDirectory>();
    private readonly IRelationshipDirectory _relationshipDirectory = Substitute.For<IRelationshipDirectory>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IDateTimeProvider _dateTimeProvider = Substitute.For<IDateTimeProvider>();
    private readonly CompanionAccess _companionAccess;
    private Ascent? _added;

    public CompanionTaggingTests()
    {
        _dateTimeProvider.UtcNow.Returns(AscentFactory.MorningUtc);
        _confirmedUserDirectory.IsConfirmedAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);
        _confirmedUserDirectory.IsConfirmedAsync(Unconfirmed, Arg.Any<CancellationToken>()).Returns(false);
        _deletedUserDirectory.IsDeletedAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(false);
        _peakCatalog.GetSnapshotAsync(AscentFactory.Aneto.PeakId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(AscentFactory.Aneto));
        GivenBlocked(Blocker);
        _companionAccess = new CompanionAccess(_relationshipDirectory, _confirmedUserDirectory, _deletedUserDirectory);
    }

    [Fact]
    public async Task Register_DropsTheBlockedTheUnconfirmedAndTheOwnerWithoutFailing()
    {
        CaptureAdded();

        Result<Guid> result = await Register([Luis, Blocker, Unconfirmed, AscentFactory.OwnerId]);

        result.IsSuccess.Should().BeTrue();
        _added!.CompanionIds.Should().Equal(Luis);
    }

    [Fact]
    public async Task Register_PrivateWithCompanions_FailsBeforeAskingAnyone()
    {
        Result<Guid> result = await Register([Luis], AscentVisibility.Private);

        result.Error.Should().Be(AscentErrors.CompanionsRequirePublicAudience);
        await _relationshipDirectory.DidNotReceive().FindManyAsync(
            Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Register_WithElevenCompanions_FailsWithTooManyCompanions()
    {
        Result<Guid> result = await Register([.. Enumerable.Range(0, 11).Select(_ => Guid.NewGuid())]);

        result.Error.Should().Be(AscentErrors.TooManyCompanions);
    }

    [Fact]
    public async Task Register_WhenSocialIsDown_FailsAsUnavailableInsteadOfLosingTags()
    {
        _relationshipDirectory.FindManyAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<IReadOnlyDictionary<Guid, OwnerRelationship>>(AscentErrors.RelationshipDirectoryUnavailable));

        Result<Guid> result = await Register([Luis]);

        result.Error.Should().Be(AscentErrors.RelationshipDirectoryUnavailable);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_WithoutCompanions_KeepsTheCurrentTags()
    {
        Ascent ascent = Existing(Luis);

        await Update(ascent, null);

        ascent.CompanionIds.Should().Equal(Luis);
    }

    [Fact]
    public async Task Update_KeepsATagThatIsNowBlockedAndOnlyValidatesTheNewcomers()
    {
        Ascent ascent = Existing(Blocker);

        Result result = await Update(ascent, [Blocker, Ana, Unconfirmed]);

        result.IsSuccess.Should().BeTrue();
        ascent.CompanionIds.Should().BeEquivalentTo([Blocker, Ana]);
    }

    [Fact]
    public async Task RemoveMyCompanionTag_WhenTagged_RemovesItAndCommits()
    {
        Ascent ascent = Existing(Luis, Ana);
        RemoveMyCompanionTagCommandHandler handler = new(_ascentRepository, _unitOfWork);

        Result result = await handler.Handle(new RemoveMyCompanionTagCommand(ascent.Id, Luis), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        ascent.CompanionIds.Should().Equal(Ana);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoveMyCompanionTag_WhenNotTagged_ReturnsNotFound()
    {
        Ascent ascent = Existing(Ana);
        RemoveMyCompanionTagCommandHandler handler = new(_ascentRepository, _unitOfWork);

        Result result = await handler.Handle(new RemoveMyCompanionTagCommand(ascent.Id, Luis), CancellationToken.None);

        result.Error.Should().Be(AscentErrors.NotFound(ascent.Id));
    }

    [Fact]
    public async Task VisibleAsync_HidesATagWithABlockBetweenOwnerAndCompanion()
    {
        IReadOnlySet<Guid> visible =
            await _companionAccess.VisibleAsync(AscentFactory.OwnerId, [Luis, Blocker], CancellationToken.None);

        visible.Should().BeEquivalentTo([Luis]);
    }

    [Fact]
    public async Task VisibleAsync_WhenSocialIsDown_HidesEveryTag()
    {
        _relationshipDirectory.FindManyAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<IReadOnlyDictionary<Guid, OwnerRelationship>>(AscentErrors.RelationshipDirectoryUnavailable));

        IReadOnlySet<Guid> visible =
            await _companionAccess.VisibleAsync(AscentFactory.OwnerId, [Luis], CancellationToken.None);

        visible.Should().BeEmpty();
    }

    private void CaptureAdded() =>
        _ascentRepository.When(repository => repository.Add(Arg.Any<Ascent>()))
            .Do(call => _added = call.Arg<Ascent>());

    private Task<Result<Guid>> Register(
        IReadOnlyCollection<Guid> companions,
        AscentVisibility visibility = AscentVisibility.Public)
    {
        RegisterAscentCommandHandler handler = new(
            _ascentRepository,
            _peakCatalog,
            _confirmedUserDirectory,
            _deletedUserDirectory,
            _companionAccess,
            _unitOfWork,
            _dateTimeProvider);

        RegisterAscentCommand command = AscentFactory.RegisterCommand() with { Visibility = visibility };

        return handler.Handle(command with { CompanionIds = companions }, CancellationToken.None);
    }

    private Task<Result> Update(Ascent ascent, IReadOnlyCollection<Guid>? companions)
    {
        UpdateAscentCommandHandler handler = new(_ascentRepository, _companionAccess, _unitOfWork, _dateTimeProvider);
        UpdateAscentCommand command = new(
            ascent.Id,
            AscentFactory.OwnerId,
            AscentFactory.Today,
            null,
            null,
            AscentConditions.Unreported,
            AscentVisibility.Public)
        {
            CompanionIds = companions,
        };

        return handler.Handle(command, CancellationToken.None);
    }

    private Ascent Existing(params Guid[] companions)
    {
        AscentDetails details = new(AscentFactory.Today, null, null, AscentConditions.Unreported, AscentVisibility.Public);
        Ascent ascent = Ascent.Create(new AscentDraft(AscentFactory.OwnerId, AscentFactory.Aneto, details, null, companions), AscentFactory.Today).Value;
        ascent.ClearDomainEvents();
        _ascentRepository.GetByIdAsync(ascent.Id, Arg.Any<CancellationToken>()).Returns(ascent);

        return ascent;
    }

    private void GivenBlocked(Guid blocked) =>
        _relationshipDirectory.FindManyAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(call => Result.Success<IReadOnlyDictionary<Guid, OwnerRelationship>>(
                call.Arg<IReadOnlyCollection<Guid>>()!.ToDictionary(
                    userId => userId,
                    userId => new OwnerRelationship(false, userId == blocked))));
}
