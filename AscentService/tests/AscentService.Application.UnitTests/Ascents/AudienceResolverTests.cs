using AscentService.Application.Abstractions;
using AscentService.Application.Ascents.Access;
using AscentService.Application.UnitTests.TestData;
using AscentService.Domain.Ascents;
using Common.Domain.Results;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace AscentService.Application.UnitTests.Ascents;

public sealed class AudienceResolverTests
{
    private readonly IRelationshipDirectory _relationshipDirectory = Substitute.For<IRelationshipDirectory>();

    private readonly AudienceResolver _resolver;

    public AudienceResolverTests() => _resolver = new AudienceResolver(_relationshipDirectory);

    [Fact]
    public async Task ResolveAsync_TheOwner_IsOwnerWithoutAskingSocial()
    {
        AscentAudience audience = await Resolve(AscentFactory.OwnerId);

        audience.Should().Be(AscentAudience.Owner);
        await ThenSocialWasNotAsked();
    }

    [Fact]
    public async Task ResolveAsync_AnAnonymousVisitor_IsAStrangerWithoutAskingSocial()
    {
        AscentAudience audience = await Resolve(null);

        audience.Should().Be(AscentAudience.Stranger);
        await ThenSocialWasNotAsked();
    }

    [Theory]
    [InlineData(true, false, AscentAudience.Follower)]
    [InlineData(false, false, AscentAudience.Stranger)]
    [InlineData(false, true, AscentAudience.Blocked)]
    [InlineData(true, true, AscentAudience.Blocked)]
    public async Task ResolveAsync_AnotherUser_FollowsTheRelationship(bool follows, bool blocked, AscentAudience expected)
    {
        _relationshipDirectory.GetAsync(AscentFactory.OtherUserId, AscentFactory.OwnerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new OwnerRelationship(follows, blocked)));

        AscentAudience audience = await Resolve(AscentFactory.OtherUserId);

        audience.Should().Be(expected);
    }

    [Fact]
    public async Task ResolveAsync_WhenSocialIsDown_IsAStranger()
    {
        _relationshipDirectory.GetAsync(AscentFactory.OtherUserId, AscentFactory.OwnerId, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<OwnerRelationship>(AscentErrors.RelationshipDirectoryUnavailable));

        AscentAudience audience = await Resolve(AscentFactory.OtherUserId);

        audience.Should().Be(AscentAudience.Stranger);
    }

    private Task<AscentAudience> Resolve(Guid? requesterId) =>
        _resolver.ResolveAsync(AscentFactory.OwnerId, requesterId, CancellationToken.None);

    private async Task ThenSocialWasNotAsked() =>
        await _relationshipDirectory.DidNotReceive()
            .GetAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
}
