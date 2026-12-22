using System.Net;
using System.Net.Http.Json;
using AscentService.Application.Ascents.GetAscentSummaries;
using AscentService.Domain.Ascents;
using FluentAssertions;
using Xunit;

namespace AscentService.IntegrationTests.Endpoints;

[Collection(nameof(AscentServiceCollection))]
public sealed class AscentSummariesEndpointTests(AscentServiceApiFactory factory)
{
    private const string AuthTokenMarker = "__cld_token__";

    [Fact]
    public async Task Summaries_ForAFollower_ReturnPublicAndFollowersOnlyWithTheOwner()
    {
        Seeded seeded = await SeedAsync();
        Guid followerId = ApiTestHelpers.NewUserId();
        factory.RelationshipDirectory.Follow(followerId, seeded.OwnerId);
        using HttpClient follower = factory.CreateAuthenticatedClient(followerId);

        IReadOnlyList<AscentFeedSummaryResponse> items = await ReadAsync(follower, seeded.AllIds);

        items.Select(item => item.Visibility).Should().BeEquivalentTo("Public", "FollowersOnly");
        items.Should().OnlyContain(item => item.UserId == seeded.OwnerId);
    }

    [Fact]
    public async Task Summaries_ForAStranger_ReturnOnlyThePublicOne()
    {
        Seeded seeded = await SeedAsync();
        using HttpClient stranger = factory.CreateAuthenticatedClient(ApiTestHelpers.NewUserId());

        IReadOnlyList<AscentFeedSummaryResponse> items = await ReadAsync(stranger, seeded.AllIds);

        items.Select(item => item.Visibility).Should().Equal("Public");
    }

    [Fact]
    public async Task Summaries_ForABlockedUser_ReturnNothing()
    {
        Seeded seeded = await SeedAsync();
        Guid blockedId = ApiTestHelpers.NewUserId();
        factory.RelationshipDirectory.Block(seeded.OwnerId, blockedId);
        using HttpClient blocked = factory.CreateAuthenticatedClient(blockedId);

        IReadOnlyList<AscentFeedSummaryResponse> items = await ReadAsync(blocked, seeded.AllIds);

        items.Should().BeEmpty();
    }

    [Fact]
    public async Task Summaries_ForAnAnonymousVisitor_ReturnOnlyThePublicOne()
    {
        Seeded seeded = await SeedAsync();
        using HttpClient visitor = factory.CreateClient();

        IReadOnlyList<AscentFeedSummaryResponse> items = await ReadAsync(visitor, seeded.AllIds);

        items.Select(item => item.Visibility).Should().Equal("Public");
    }

    [Fact]
    public async Task Summaries_ManyOwners_AskSocialOnceForTheWholePage()
    {
        Seeded first = await SeedAsync();
        Seeded second = await SeedAsync();
        using HttpClient viewer = factory.CreateAuthenticatedClient(ApiTestHelpers.NewUserId());
        factory.RelationshipDirectory.ResetLookups();

        await ReadAsync(viewer, [.. first.AllIds, .. second.AllIds]);

        factory.RelationshipDirectory.BatchLookups.Should().Be(1);
        factory.RelationshipDirectory.Lookups.Should().Be(0);
    }

    [Fact]
    public async Task Summaries_SignTheThumbnailWithThePrivateLifetimeForFollowersOnly()
    {
        Seeded seeded = await SeedAsync();
        Guid followerId = ApiTestHelpers.NewUserId();
        factory.RelationshipDirectory.Follow(followerId, seeded.OwnerId);
        using HttpClient follower = factory.CreateAuthenticatedClient(followerId);

        IReadOnlyList<AscentFeedSummaryResponse> items = await ReadAsync(follower, seeded.AllIds);
        string publicUrl = items.Single(item => item.Visibility == "Public").ThumbnailUrl!;
        string followersUrl = items.Single(item => item.Visibility == "FollowersOnly").ThumbnailUrl!;

        followersUrl.Should().Contain(AuthTokenMarker);
        ExpiryOf(followersUrl).Should().BeLessThan(ExpiryOf(publicUrl));
    }

    [Fact]
    public async Task Summaries_WithMoreThanAHundredIds_Return400()
    {
        using HttpClient visitor = factory.CreateClient();
        string query = string.Join('&', Enumerable.Range(0, 101).Select(_ => $"ids={Guid.CreateVersion7()}"));

        HttpResponseMessage response = await visitor.GetAsync($"/api/ascents/summaries?{query}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Summaries_WithoutIds_ReturnAnEmptyList()
    {
        using HttpClient visitor = factory.CreateClient();

        IReadOnlyList<AscentFeedSummaryResponse>? items =
            await visitor.GetFromJsonAsync<IReadOnlyList<AscentFeedSummaryResponse>>("/api/ascents/summaries");

        items.Should().BeEmpty();
    }

    private async Task<Seeded> SeedAsync()
    {
        Guid ownerId = ApiTestHelpers.NewUserId();
        using HttpClient owner = await factory.CreateConfirmedClientAsync(ownerId);
        List<Guid> ids = [];

        foreach (AscentVisibility visibility in Enum.GetValues<AscentVisibility>())
        {
            Guid ascentId = await owner.RegisterAscentAsync(new
            {
                peakId = factory.PeakCatalog.Register().PeakId,
                ascentDate = "2026-07-01",
                visibility = visibility.ToString()
            });
            await owner.AddPhotoAsync(ascentId);
            ids.Add(ascentId);
        }

        return new Seeded(ownerId, ids);
    }

    private static async Task<IReadOnlyList<AscentFeedSummaryResponse>> ReadAsync(HttpClient client, IEnumerable<Guid> ids)
    {
        string query = string.Join('&', ids.Select(id => $"ids={id}"));

        return (await client.GetFromJsonAsync<IReadOnlyList<AscentFeedSummaryResponse>>($"/api/ascents/summaries?{query}"))!;
    }

    private static long ExpiryOf(string signedUrl)
    {
        int start = signedUrl.IndexOf("exp=", StringComparison.Ordinal) + 4;
        int end = signedUrl.IndexOf('~', start);

        return long.Parse(
            end < 0 ? signedUrl[start..] : signedUrl[start..end],
            System.Globalization.CultureInfo.InvariantCulture);
    }

    private sealed record Seeded(Guid OwnerId, IReadOnlyList<Guid> AllIds);
}
