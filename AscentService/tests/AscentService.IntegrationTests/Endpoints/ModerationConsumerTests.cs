using System.Net;
using System.Net.Http.Json;
using AscentService.Application.Ascents.GetAscentById;
using AscentService.Application.Ascents.ListMostClimbedPeaks;
using AscentService.Application.Ascents.ListMyAscents;
using AscentService.Domain.Ascents;
using Common.API.Responses;
using Common.Contracts.Moderation;
using FluentAssertions;
using Xunit;

namespace AscentService.IntegrationTests.Endpoints;

[Collection(nameof(AscentServiceCollection))]
public sealed class ModerationConsumerTests(AscentServiceApiFactory factory)
{
    private const string RankingRoute = "/api/ascents/peaks/most-climbed?page=1&size=100";

    [Fact]
    public async Task HidingAPublicAscent_TakesItOutOfMostClimbed_AndRestoringBringsItBack()
    {
        PeakSnapshot peak = factory.PeakCatalog.Register("Posets", 3375);
        (Guid owner, Guid ascentId, _) = await PublicAscentAsync(peak);

        await factory.PublishAsync(Hidden("Ascent", ascentId, owner));
        await factory.WaitForModerationStatusAsync(ModerationStatus.Hidden, ascentId);
        IReadOnlyList<MostClimbedPeakResponse> whileHidden = await RankingAsync();
        await factory.PublishAsync(Restored("Ascent", ascentId, owner));
        await factory.WaitForModerationStatusAsync(ModerationStatus.Visible, ascentId);

        whileHidden.Should().NotContain(item => item.PeakId == peak.PeakId);
        (await RankingAsync()).Should().ContainSingle(item => item.PeakId == peak.PeakId && item.AscentCount == 1);
    }

    [Fact]
    public async Task AHiddenAscent_IsNotFoundForOthersButMarkedForItsOwner()
    {
        (Guid owner, Guid ascentId, HttpClient ownerClient) = await PublicAscentAsync(factory.PeakCatalog.Register("Aneto", 3404));
        Guid follower = ApiTestHelpers.NewUserId();
        factory.RelationshipDirectory.Follow(follower, owner);

        await factory.PublishAsync(Hidden("Ascent", ascentId, owner));
        await factory.WaitForModerationStatusAsync(ModerationStatus.Hidden, ascentId);
        using HttpClient anonymous = factory.CreateClient();
        using HttpClient followerClient = factory.CreateAuthenticatedClient(follower);
        AscentResponse mine = (await ownerClient.GetFromJsonAsync<AscentResponse>(ApiTestHelpers.AscentRoute(ascentId)))!;
        PagedResponse<AscentSummaryResponse> byUser = (await anonymous.GetFromJsonAsync<PagedResponse<AscentSummaryResponse>>(
            ApiTestHelpers.ByUserRoute(owner)))!;
        PagedResponse<AscentSummaryResponse> myList =
            (await ownerClient.GetFromJsonAsync<PagedResponse<AscentSummaryResponse>>("/api/ascents"))!;

        (await anonymous.GetAsync(ApiTestHelpers.AscentRoute(ascentId))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await followerClient.GetAsync(ApiTestHelpers.AscentRoute(ascentId))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        mine.ModerationStatus.Should().Be("Hidden");
        byUser.Items.Should().NotContain(item => item.Id == ascentId);
        myList.Items.Should().ContainSingle(item => item.Id == ascentId && item.ModerationStatus == "Hidden");
        ownerClient.Dispose();
    }

    [Fact]
    public async Task HidingAnAscent_AnnouncesItsModerationStatus()
    {
        (Guid owner, Guid ascentId, HttpClient ownerClient) = await PublicAscentAsync(factory.PeakCatalog.Register("Monte Perdido", 3355));
        ownerClient.Dispose();

        await factory.PublishAsync(Hidden("Ascent", ascentId, owner));
        await factory.WaitForModerationStatusAsync(ModerationStatus.Hidden, ascentId);

        (await factory.ReadUpdatedOutboxContentsAsync(ascentId)).Should().ContainSingle(content => content.Contains("Hidden"));
    }

    [Fact]
    public async Task AHiddenPhoto_IsOnlyDeliveredToItsOwner()
    {
        (Guid owner, Guid ascentId, HttpClient ownerClient) = await PublicAscentAsync(factory.PeakCatalog.Register("Balaitús", 3144));
        AscentPhotoResponse hidden = await ownerClient.AddPhotoAsync(ascentId);
        AscentPhotoResponse kept = await ownerClient.AddPhotoAsync(ascentId);

        await factory.PublishAsync(Hidden("Photo", hidden.Id, owner));
        await factory.WaitForModerationStatusAsync(ModerationStatus.Hidden, ascentId, hidden.Id);
        using HttpClient anonymous = factory.CreateClient();
        AscentResponse asVisitor = (await anonymous.GetFromJsonAsync<AscentResponse>(ApiTestHelpers.AscentRoute(ascentId)))!;
        AscentResponse asOwner = (await ownerClient.GetFromJsonAsync<AscentResponse>(ApiTestHelpers.AscentRoute(ascentId)))!;
        PagedResponse<AscentSummaryResponse> byUser = (await anonymous.GetFromJsonAsync<PagedResponse<AscentSummaryResponse>>(
            ApiTestHelpers.ByUserRoute(owner)))!;

        asVisitor.Photos.Select(photo => photo.Id).Should().Equal(kept.Id);
        asOwner.Photos.Should().HaveCount(2).And.ContainSingle(photo => photo.Id == hidden.Id && photo.ModerationStatus == "Hidden");
        byUser.Items.Single(item => item.Id == ascentId).ThumbnailUrl.Should().Contain(AssetOf(kept.SecureUrl));
        (await ownerClient.UploadPhotoAsync(ascentId, ApiTestHelpers.JpegBytes)).StatusCode.Should().Be(HttpStatusCode.Created);
        (await ownerClient.UploadPhotoAsync(ascentId, ApiTestHelpers.JpegBytes)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        ownerClient.Dispose();
    }

    [Fact]
    public async Task AModerationForAnotherOwner_IsIgnored()
    {
        (_, Guid ascentId, HttpClient ownerClient) = await PublicAscentAsync(factory.PeakCatalog.Register("Vignemale", 3298));
        ownerClient.Dispose();
        Guid stranger = ApiTestHelpers.NewUserId();
        ContentHidden mismatch = Hidden("Ascent", ascentId, stranger);

        await factory.PublishAsync(mismatch);
        await factory.PublishAsync(Hidden("Ascent", Guid.CreateVersion7(), stranger));
        await Task.Delay(TimeSpan.FromSeconds(2));

        (await factory.ReadModerationStatusAsync(ascentId)).Should().Be(ModerationStatus.Visible);
    }

    [Fact]
    public async Task AFollower_OfAHiddenProfile_NoLongerSeesItsAscents()
    {
        (Guid owner, Guid ascentId, HttpClient ownerClient) = await PublicAscentAsync(factory.PeakCatalog.Register("Pica d'Estats", 3143));
        Guid follower = ApiTestHelpers.NewUserId();
        factory.RelationshipDirectory.Follow(follower, owner);
        factory.ProfileDirectory.Hide(owner);
        using HttpClient followerClient = factory.CreateAuthenticatedClient(follower);

        (await followerClient.GetAsync(ApiTestHelpers.AscentRoute(ascentId))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await followerClient.GetAsync(ApiTestHelpers.ByUserRoute(owner))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ownerClient.GetAsync(ApiTestHelpers.AscentRoute(ascentId))).StatusCode.Should().Be(HttpStatusCode.OK);
        ownerClient.Dispose();
    }

    private static ContentHidden Hidden(string targetType, Guid targetId, Guid ownerId) => new()
    {
        MessageId = Guid.CreateVersion7(),
        OccurredAtUtc = DateTime.UtcNow,
        TargetType = targetType,
        TargetId = targetId,
        OwnerUserId = ownerId,
        ActionId = Guid.CreateVersion7()
    };

    private static ContentRestored Restored(string targetType, Guid targetId, Guid ownerId) => new()
    {
        MessageId = Guid.CreateVersion7(),
        OccurredAtUtc = DateTime.UtcNow,
        TargetType = targetType,
        TargetId = targetId,
        OwnerUserId = ownerId,
        ActionId = Guid.CreateVersion7()
    };

    private async Task<(Guid Owner, Guid AscentId, HttpClient OwnerClient)> PublicAscentAsync(PeakSnapshot peak)
    {
        Guid owner = ApiTestHelpers.NewUserId();
        HttpClient client = await factory.CreateConfirmedClientAsync(owner);
        Guid ascentId = await client.RegisterAscentAsync(new
        {
            peakId = peak.PeakId,
            ascentDate = "2026-07-01",
            visibility = nameof(AscentVisibility.Public)
        });

        return (owner, ascentId, client);
    }

    private static string AssetOf(string url) => new Uri(url).Segments[^1];

    private async Task<IReadOnlyList<MostClimbedPeakResponse>> RankingAsync()
    {
        using HttpClient visitor = factory.CreateClient();

        return (await visitor.GetFromJsonAsync<PagedResponse<MostClimbedPeakResponse>>(RankingRoute))!.Items;
    }
}
