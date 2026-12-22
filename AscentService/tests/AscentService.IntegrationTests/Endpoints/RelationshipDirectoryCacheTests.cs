using System.Net;
using AscentService.Domain.Ascents;
using Common.Contracts.Social;
using FluentAssertions;
using Xunit;

namespace AscentService.IntegrationTests.Endpoints;

[Collection(nameof(AscentServiceCollection))]
public sealed class RelationshipDirectoryCacheTests(AscentServiceApiFactory factory)
{
    [Fact]
    public async Task GetById_TwiceByAStranger_AsksSocialOnlyOnce()
    {
        (_, Guid ascentId) = await FollowersOnlyAscentAsync();
        using HttpClient stranger = factory.CreateAuthenticatedClient(ApiTestHelpers.NewUserId());
        factory.RelationshipDirectory.ResetLookups();

        await stranger.GetAsync(ApiTestHelpers.AscentRoute(ascentId));
        await stranger.GetAsync(ApiTestHelpers.AscentRoute(ascentId));

        factory.RelationshipDirectory.Lookups.Should().Be(1);
    }

    [Fact]
    public async Task GetById_TwiceByAFollower_AsksSocialEachTime()
    {
        (Guid ownerId, Guid ascentId) = await FollowersOnlyAscentAsync();
        Guid followerId = ApiTestHelpers.NewUserId();
        factory.RelationshipDirectory.Follow(followerId, ownerId);
        using HttpClient follower = factory.CreateAuthenticatedClient(followerId);
        factory.RelationshipDirectory.ResetLookups();

        await follower.GetAsync(ApiTestHelpers.AscentRoute(ascentId));
        await follower.GetAsync(ApiTestHelpers.AscentRoute(ascentId));

        factory.RelationshipDirectory.Lookups.Should().Be(2);
    }

    [Fact]
    public async Task GetById_TwiceByABlockedUser_AsksSocialEachTime()
    {
        (Guid ownerId, Guid ascentId) = await FollowersOnlyAscentAsync();
        Guid blockedId = ApiTestHelpers.NewUserId();
        factory.RelationshipDirectory.Block(ownerId, blockedId);
        using HttpClient blocked = factory.CreateAuthenticatedClient(blockedId);
        factory.RelationshipDirectory.ResetLookups();

        await blocked.GetAsync(ApiTestHelpers.AscentRoute(ascentId));
        await blocked.GetAsync(ApiTestHelpers.AscentRoute(ascentId));

        factory.RelationshipDirectory.Lookups.Should().Be(2);
    }

    [Fact]
    public async Task GetById_AfterTheFollowIsAccepted_ShowsTheAscentWithoutWaitingForTheCache()
    {
        (Guid ownerId, Guid ascentId) = await FollowersOnlyAscentAsync();
        Guid viewerId = ApiTestHelpers.NewUserId();
        using HttpClient viewer = factory.CreateAuthenticatedClient(viewerId);
        (await viewer.GetAsync(ApiTestHelpers.AscentRoute(ascentId))).StatusCode.Should().Be(HttpStatusCode.NotFound);

        factory.RelationshipDirectory.Follow(viewerId, ownerId);
        await factory.PublishFollowAcceptedAsync(new FollowAccepted
        {
            MessageId = Guid.CreateVersion7(),
            OccurredAtUtc = DateTime.UtcNow,
            FollowerId = viewerId,
            FolloweeId = ownerId
        });

        (await WaitUntilVisibleAsync(viewer, ascentId)).Should().BeTrue();
    }

    private async Task<(Guid OwnerId, Guid AscentId)> FollowersOnlyAscentAsync()
    {
        Guid ownerId = ApiTestHelpers.NewUserId();
        using HttpClient owner = await factory.CreateConfirmedClientAsync(ownerId);
        Guid ascentId = await owner.RegisterAscentAsync(new
        {
            peakId = factory.PeakCatalog.Register().PeakId,
            ascentDate = "2026-07-01",
            visibility = nameof(AscentVisibility.FollowersOnly)
        });

        return (ownerId, ascentId);
    }

    private static async Task<bool> WaitUntilVisibleAsync(HttpClient viewer, Guid ascentId)
    {
        for (int attempt = 0; attempt < 20; attempt++)
        {
            HttpResponseMessage response = await viewer.GetAsync(ApiTestHelpers.AscentRoute(ascentId));

            if (response.StatusCode == HttpStatusCode.OK)
            {
                return true;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500));
        }

        return false;
    }
}
