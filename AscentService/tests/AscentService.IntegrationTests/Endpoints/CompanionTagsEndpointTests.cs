using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using AscentService.Application.Ascents.ExportMyData;
using AscentService.Application.Ascents.GetAscentById;
using AscentService.Application.Ascents.GetAscentSummaries;
using AscentService.Domain.Ascents;
using Common.API.Responses;
using Common.Contracts.Users;
using FluentAssertions;
using Xunit;

namespace AscentService.IntegrationTests.Endpoints;

[Collection(nameof(AscentServiceCollection))]
public sealed class CompanionTagsEndpointTests(AscentServiceApiFactory factory)
{
    [Fact]
    public async Task Register_WithCompanions_KeepsTheValidOnesAndDropsTheRestWithoutFailing()
    {
        Guid ownerId = ApiTestHelpers.NewUserId();
        Guid luis = await ConfirmedAsync();
        Guid blocker = await ConfirmedAsync();
        Guid unconfirmed = ApiTestHelpers.NewUserId();
        factory.RelationshipDirectory.Block(blocker, ownerId);
        using HttpClient owner = await factory.CreateConfirmedClientAsync(ownerId);

        Guid ascentId = await owner.RegisterAscentAsync(Body(AscentVisibility.Public, [luis, blocker, unconfirmed, ownerId]));

        (await factory.ReadCompanionIdsAsync(ascentId)).Should().Equal(luis);
        (await factory.ReadRegisteredOutboxContentsAsync(ascentId)).Should().ContainSingle()
            .Which.Should().Contain(luis.ToString());
    }

    [Fact]
    public async Task Register_PrivateWithCompanions_IsRejected()
    {
        using HttpClient owner = await factory.CreateConfirmedClientAsync(ApiTestHelpers.NewUserId());

        HttpResponseMessage response = await owner.PostAsJsonAsync(
            "/api/ascents", Body(AscentVisibility.Private, [await ConfirmedAsync()]));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain(AscentErrors.CompanionsRequirePublicAudience.Code);
    }

    [Fact]
    public async Task Register_WithElevenCompanions_IsRejected()
    {
        using HttpClient owner = await factory.CreateConfirmedClientAsync(ApiTestHelpers.NewUserId());
        Guid[] eleven = [.. Enumerable.Range(0, 11).Select(_ => ApiTestHelpers.NewUserId())];

        HttpResponseMessage response = await owner.PostAsJsonAsync("/api/ascents", Body(AscentVisibility.Public, eleven));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain(AscentErrors.TooManyCompanions.Code);
    }

    [Fact]
    public async Task Register_RetriedWithTheSameClientId_ReturnsTheSameAscentWithItsTags()
    {
        Guid luis = await ConfirmedAsync();
        using HttpClient owner = await factory.CreateConfirmedClientAsync(ApiTestHelpers.NewUserId());
        Guid clientAscentId = Guid.CreateVersion7();
        object body = Body(AscentVisibility.Public, [luis], clientAscentId);

        Guid first = await owner.RegisterAscentAsync(body);
        Guid second = await owner.RegisterAscentAsync(body);

        second.Should().Be(first);
        (await factory.ReadCompanionIdsAsync(first)).Should().Equal(luis);
    }

    [Fact]
    public async Task GetById_TheCompanionSeesAFollowersOnlyAscentAndAStrangerDoesNot()
    {
        Guid ownerId = ApiTestHelpers.NewUserId();
        Guid luis = ApiTestHelpers.NewUserId();
        Guid ascentId = await factory.InsertTaggedAscentDirectlyAsync(ownerId, AscentVisibility.FollowersOnly, luis);
        using HttpClient companion = factory.CreateAuthenticatedClient(luis);
        using HttpClient stranger = factory.CreateAuthenticatedClient(ApiTestHelpers.NewUserId());

        AscentResponse? seen = await companion.GetFromJsonAsync<AscentResponse>(ApiTestHelpers.AscentRoute(ascentId));
        HttpResponseMessage hidden = await stranger.GetAsync(ApiTestHelpers.AscentRoute(ascentId));

        seen!.CompanionIds.Should().Equal(luis);
        hidden.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetById_ABlockBetweenOwnerAndCompanion_HidesTheTagForEveryone()
    {
        Guid ownerId = ApiTestHelpers.NewUserId();
        Guid luis = ApiTestHelpers.NewUserId();
        Guid ana = ApiTestHelpers.NewUserId();
        Guid ascentId = await factory.InsertTaggedAscentDirectlyAsync(ownerId, AscentVisibility.Public, luis, ana);
        factory.RelationshipDirectory.Block(luis, ownerId);
        using HttpClient owner = factory.CreateAuthenticatedClient(ownerId);

        AscentResponse? ascent = await owner.GetFromJsonAsync<AscentResponse>(ApiTestHelpers.AscentRoute(ascentId));

        ascent!.CompanionIds.Should().Equal(ana);
    }

    [Fact]
    public async Task Update_WithoutCompanionIds_KeepsTheTagsAndWithThemReplacesTheList()
    {
        Guid luis = await ConfirmedAsync();
        Guid ana = await ConfirmedAsync();
        using HttpClient owner = await factory.CreateConfirmedClientAsync(ApiTestHelpers.NewUserId());
        Guid ascentId = await owner.RegisterAscentAsync(Body(AscentVisibility.Public, [luis]));
        string route = ApiTestHelpers.AscentRoute(ascentId);

        HttpResponseMessage keep = await owner.PutAsJsonAsync(route, new { ascentDate = "2026-07-01", visibility = "Public" });
        IReadOnlyList<Guid> kept = await factory.ReadCompanionIdsAsync(ascentId);
        HttpResponseMessage replace = await owner.PutAsJsonAsync(
            route, new { ascentDate = "2026-07-01", visibility = "Public", companionIds = new[] { ana } });

        keep.StatusCode.Should().Be(HttpStatusCode.NoContent);
        kept.Should().Equal(luis);
        replace.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await factory.ReadCompanionIdsAsync(ascentId)).Should().Equal(ana);
    }

    [Fact]
    public async Task RemoveMe_TakesTheCompanionOutAndASecondCallIsNotFound()
    {
        Guid ownerId = ApiTestHelpers.NewUserId();
        Guid luis = ApiTestHelpers.NewUserId();
        Guid ascentId = await factory.InsertTaggedAscentDirectlyAsync(ownerId, AscentVisibility.FollowersOnly, luis);
        using HttpClient companion = factory.CreateAuthenticatedClient(luis);
        string route = string.Create(CultureInfo.InvariantCulture, $"/api/ascents/{ascentId}/companions/me");

        HttpResponseMessage first = await companion.DeleteAsync(route);
        HttpResponseMessage second = await companion.DeleteAsync(route);
        HttpResponseMessage read = await companion.GetAsync(ApiTestHelpers.AscentRoute(ascentId));

        first.StatusCode.Should().Be(HttpStatusCode.NoContent);
        second.StatusCode.Should().Be(HttpStatusCode.NotFound);
        read.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await factory.ReadUpdatedOutboxContentsAsync(ascentId)).Should().ContainSingle();
    }

    [Fact]
    public async Task RemoveMe_WithoutAToken_IsUnauthorized()
    {
        using HttpClient anonymous = factory.CreateClient();

        HttpResponseMessage response = await anonymous.DeleteAsync(
            string.Create(CultureInfo.InvariantCulture, $"/api/ascents/{Guid.CreateVersion7()}/companions/me"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Tagged_ListsWhatEachViewerMaySeeAndHidesBlockedOwners()
    {
        Guid luis = ApiTestHelpers.NewUserId();
        Guid friend = ApiTestHelpers.NewUserId();
        Guid blockedOwner = ApiTestHelpers.NewUserId();
        Guid open = await factory.InsertTaggedAscentDirectlyAsync(ApiTestHelpers.NewUserId(), AscentVisibility.Public, luis);
        Guid closed = await factory.InsertTaggedAscentDirectlyAsync(ApiTestHelpers.NewUserId(), AscentVisibility.FollowersOnly, luis);
        await factory.InsertTaggedAscentDirectlyAsync(blockedOwner, AscentVisibility.Public, luis);
        await factory.InsertTaggedAscentDirectlyAsync(ApiTestHelpers.NewUserId(), AscentVisibility.Public, friend);
        factory.RelationshipDirectory.Block(luis, blockedOwner);

        IReadOnlyList<Guid> anonymous = await TaggedAsync(factory.CreateClient(), luis);
        IReadOnlyList<Guid> himself = await TaggedAsync(factory.CreateAuthenticatedClient(luis), luis);

        anonymous.Should().Equal(open);
        himself.Should().BeEquivalentTo([open, closed]);
    }

    [Fact]
    public async Task Export_IncludesTheAscentsWhereTheUserIsTagged()
    {
        Guid ownerId = ApiTestHelpers.NewUserId();
        Guid luis = ApiTestHelpers.NewUserId();
        Guid ascentId = await factory.InsertTaggedAscentDirectlyAsync(ownerId, AscentVisibility.Public, luis);
        using HttpClient companion = factory.CreateAuthenticatedClient(luis);

        AscentExportResponse? export = await companion.GetFromJsonAsync<AscentExportResponse>("/api/ascents/me/export");

        export!.TaggedIn.Should().ContainSingle().Which.Should().Match<TaggedAscentExport>(
            tagged => tagged.AscentId == ascentId && tagged.OwnerId == ownerId);
    }

    [Fact]
    public async Task UserDeleted_OfTheCompanion_RemovesTheirTags()
    {
        Guid luis = ApiTestHelpers.NewUserId();
        Guid ana = ApiTestHelpers.NewUserId();
        Guid ascentId = await factory.InsertTaggedAscentDirectlyAsync(ApiTestHelpers.NewUserId(), AscentVisibility.Public, luis, ana);

        await factory.PublishUserDeletedAsync(new UserDeleted
        {
            MessageId = Guid.CreateVersion7(),
            UserId = luis,
            OccurredAtUtc = DateTime.UtcNow
        });

        (await WaitForCompanionsAsync(ascentId, [ana])).Should().BeTrue();
    }

    private async Task<bool> WaitForCompanionsAsync(Guid ascentId, Guid[] expected)
    {
        for (int attempt = 0; attempt < 20; attempt++)
        {
            if ((await factory.ReadCompanionIdsAsync(ascentId)).SequenceEqual(expected))
            {
                return true;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }

        return false;
    }

    private static async Task<IReadOnlyList<Guid>> TaggedAsync(HttpClient client, Guid userId)
    {
        using (client)
        {
            PagedResponse<AscentFeedSummaryResponse>? page = await client.GetFromJsonAsync<PagedResponse<AscentFeedSummaryResponse>>(
                string.Create(CultureInfo.InvariantCulture, $"/api/ascents/by-user/{userId}/tagged"));

            return [.. page!.Items.Select(item => item.Id)];
        }
    }

    private async Task<Guid> ConfirmedAsync()
    {
        Guid userId = ApiTestHelpers.NewUserId();
        await factory.ConfirmUserAsync(userId);

        return userId;
    }

    private object Body(AscentVisibility visibility, IReadOnlyCollection<Guid> companions, Guid? clientAscentId = null) => new
    {
        peakId = factory.PeakCatalog.Register().PeakId,
        ascentDate = "2026-07-01",
        visibility = visibility.ToString(),
        companionIds = companions,
        clientAscentId
    };
}
