using System.Net;
using System.Net.Http.Json;
using AscentService.Application.Ascents.GetAscentById;
using AscentService.Application.Ascents.ListMyAscents;
using AscentService.Domain.Ascents;
using Common.API.Responses;
using FluentAssertions;
using Xunit;

namespace AscentService.IntegrationTests.Endpoints;

[Collection(nameof(AscentServiceCollection))]
public sealed class FollowersOnlyVisibilityTests(AscentServiceApiFactory factory)
{
    private const string Nothing = "";
    private const string Hidden = "404";
    private const string All = "Public,FollowersOnly,Private";
    private const string PublicAndFollowersOnly = "Public,FollowersOnly";
    private const string OnlyPublic = "Public";

    public enum Requester
    {
        Owner,
        Follower,
        Stranger,
        Blocked,
        Anonymous,
        FollowerWhileSocialIsDown
    }

    [Theory]
    [InlineData(Requester.Owner, true, All)]
    [InlineData(Requester.Owner, false, All)]
    [InlineData(Requester.Follower, true, PublicAndFollowersOnly)]
    [InlineData(Requester.Follower, false, PublicAndFollowersOnly)]
    [InlineData(Requester.Stranger, true, OnlyPublic)]
    [InlineData(Requester.Stranger, false, Nothing)]
    [InlineData(Requester.Blocked, true, Nothing)]
    [InlineData(Requester.Blocked, false, Nothing)]
    [InlineData(Requester.Anonymous, true, OnlyPublic)]
    [InlineData(Requester.Anonymous, false, Nothing)]
    [InlineData(Requester.FollowerWhileSocialIsDown, true, OnlyPublic)]
    [InlineData(Requester.FollowerWhileSocialIsDown, false, Nothing)]
    public async Task GetById_AppliesTheVisibilityTable(Requester requester, bool publicProfile, string expected)
    {
        Scenario scenario = await ArrangeAsync(requester, publicProfile);

        try
        {
            IReadOnlyList<string> visible = await ReadEachAscentAsync(scenario);

            visible.Should().BeEquivalentTo(Split(expected));
        }
        finally
        {
            factory.RelationshipDirectory.IsDown = false;
            scenario.Client.Dispose();
        }
    }

    [Theory]
    [InlineData(Requester.Owner, true, OnlyPublic)]
    [InlineData(Requester.Owner, false, OnlyPublic)]
    [InlineData(Requester.Follower, true, PublicAndFollowersOnly)]
    [InlineData(Requester.Follower, false, PublicAndFollowersOnly)]
    [InlineData(Requester.Stranger, true, OnlyPublic)]
    [InlineData(Requester.Stranger, false, Hidden)]
    [InlineData(Requester.Blocked, true, Hidden)]
    [InlineData(Requester.Blocked, false, Hidden)]
    [InlineData(Requester.Anonymous, true, OnlyPublic)]
    [InlineData(Requester.Anonymous, false, Hidden)]
    [InlineData(Requester.FollowerWhileSocialIsDown, true, OnlyPublic)]
    [InlineData(Requester.FollowerWhileSocialIsDown, false, Hidden)]
    public async Task ListByUser_AppliesTheVisibilityTable(Requester requester, bool publicProfile, string expected)
    {
        Scenario scenario = await ArrangeAsync(requester, publicProfile);

        try
        {
            string listed = await ListAsync(scenario);

            listed.Should().Be(expected);
        }
        finally
        {
            factory.RelationshipDirectory.IsDown = false;
            scenario.Client.Dispose();
        }
    }

    [Fact]
    public async Task GetById_AfterUnfollowing_HidesTheFollowersOnlyAscentOnTheNextRead()
    {
        Scenario scenario = await ArrangeAsync(Requester.Follower, publicProfile: true);
        using HttpClient follower = scenario.Client;
        string route = ApiTestHelpers.AscentRoute(scenario.Ascents[AscentVisibility.FollowersOnly]);
        (await follower.GetAsync(route)).StatusCode.Should().Be(HttpStatusCode.OK);

        factory.RelationshipDirectory.Unfollow(scenario.ViewerId, scenario.OwnerId);

        (await follower.GetAsync(route)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Register_AsFollowersOnly_KeepsTheVisibility()
    {
        using HttpClient owner = await factory.CreateConfirmedClientAsync(ApiTestHelpers.NewUserId());

        Guid ascentId = await owner.RegisterAscentAsync(Body(AscentVisibility.FollowersOnly));
        AscentResponse? ascent = await owner.GetFromJsonAsync<AscentResponse>(ApiTestHelpers.AscentRoute(ascentId));

        ascent!.Visibility.Should().Be(nameof(AscentVisibility.FollowersOnly));
    }

    [Fact]
    public async Task Update_ToFollowersOnly_HidesTheAscentFromAnonymousVisitors()
    {
        using HttpClient owner = await factory.CreateConfirmedClientAsync(ApiTestHelpers.NewUserId());
        Guid ascentId = await owner.RegisterAscentAsync(Body(AscentVisibility.Public));

        HttpResponseMessage update = await owner.PutAsJsonAsync(
            ApiTestHelpers.AscentRoute(ascentId),
            new { ascentDate = "2026-07-01", visibility = nameof(AscentVisibility.FollowersOnly) });
        using HttpClient visitor = factory.CreateClient();
        HttpResponseMessage read = await visitor.GetAsync(ApiTestHelpers.AscentRoute(ascentId));

        update.StatusCode.Should().Be(HttpStatusCode.NoContent);
        read.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private async Task<Scenario> ArrangeAsync(Requester requester, bool publicProfile)
    {
        Guid ownerId = ApiTestHelpers.NewUserId();
        Guid viewerId = ApiTestHelpers.NewUserId();
        Dictionary<AscentVisibility, Guid> ascents = await RegisterOneOfEachAsync(ownerId);

        if (!publicProfile)
        {
            factory.ProfileDirectory.MakePrivate(ownerId);
        }

        Relate(requester, ownerId, viewerId);

        return new Scenario(ownerId, viewerId, ascents, ClientFor(requester, ownerId, viewerId));
    }

    private async Task<Dictionary<AscentVisibility, Guid>> RegisterOneOfEachAsync(Guid ownerId)
    {
        using HttpClient owner = await factory.CreateConfirmedClientAsync(ownerId);
        Dictionary<AscentVisibility, Guid> ascents = [];

        foreach (AscentVisibility visibility in Enum.GetValues<AscentVisibility>())
        {
            ascents[visibility] = await owner.RegisterAscentAsync(Body(visibility));
        }

        return ascents;
    }

    private void Relate(Requester requester, Guid ownerId, Guid viewerId)
    {
        if (requester is Requester.Follower or Requester.FollowerWhileSocialIsDown)
        {
            factory.RelationshipDirectory.Follow(viewerId, ownerId);
        }

        if (requester is Requester.Blocked)
        {
            factory.RelationshipDirectory.Block(ownerId, viewerId);
        }

        factory.RelationshipDirectory.IsDown = requester is Requester.FollowerWhileSocialIsDown;
    }

    private HttpClient ClientFor(Requester requester, Guid ownerId, Guid viewerId) => requester switch
    {
        Requester.Owner => factory.CreateAuthenticatedClient(ownerId),
        Requester.Anonymous => factory.CreateClient(),
        _ => factory.CreateAuthenticatedClient(viewerId)
    };

    private static async Task<IReadOnlyList<string>> ReadEachAscentAsync(Scenario scenario)
    {
        List<string> visible = [];

        foreach ((AscentVisibility visibility, Guid ascentId) in scenario.Ascents)
        {
            HttpResponseMessage response = await scenario.Client.GetAsync(ApiTestHelpers.AscentRoute(ascentId));

            if (response.StatusCode == HttpStatusCode.OK)
            {
                visible.Add(visibility.ToString());
            }
        }

        return visible;
    }

    private static async Task<string> ListAsync(Scenario scenario)
    {
        HttpResponseMessage response = await scenario.Client.GetAsync(ApiTestHelpers.ByUserRoute(scenario.OwnerId));

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return Hidden;
        }

        PagedResponse<AscentSummaryResponse>? page =
            await response.Content.ReadFromJsonAsync<PagedResponse<AscentSummaryResponse>>();

        return string.Join(',', Split(All).Where(visibility => page!.Items.Any(item => item.Visibility == visibility)));
    }

    private static string[] Split(string visibilities) =>
        visibilities.Split(',', StringSplitOptions.RemoveEmptyEntries);

    private object Body(AscentVisibility visibility) => new
    {
        peakId = factory.PeakCatalog.Register().PeakId,
        ascentDate = "2026-07-01",
        visibility = visibility.ToString()
    };

    private sealed record Scenario(
        Guid OwnerId,
        Guid ViewerId,
        IReadOnlyDictionary<AscentVisibility, Guid> Ascents,
        HttpClient Client);
}
