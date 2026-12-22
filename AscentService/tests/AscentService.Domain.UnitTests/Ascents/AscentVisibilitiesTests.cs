using AscentService.Domain.Ascents;
using FluentAssertions;
using Xunit;

namespace AscentService.Domain.UnitTests.Ascents;

public sealed class AscentVisibilitiesTests
{
    [Theory]
    [InlineData(AscentAudience.Owner)]
    [InlineData(AscentAudience.Stranger)]
    public void ListedFor_OwnerAndStranger_ListOnlyPublicAscents(AscentAudience audience) =>
        AscentVisibilities.ListedFor(audience).Should().Equal(AscentVisibility.Public);

    [Fact]
    public void ListedFor_Follower_AddsFollowersOnly() =>
        AscentVisibilities.ListedFor(AscentAudience.Follower)
            .Should().BeEquivalentTo([AscentVisibility.Public, AscentVisibility.FollowersOnly]);

    [Fact]
    public void ListedFor_Blocked_ListsNothing() =>
        AscentVisibilities.ListedFor(AscentAudience.Blocked).Should().BeEmpty();
}
