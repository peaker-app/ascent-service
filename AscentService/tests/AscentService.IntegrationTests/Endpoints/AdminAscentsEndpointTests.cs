using System.Globalization;
using System.Net;
using AscentService.Application.Ascents.ReplayAllAscents;
using AscentService.Application.Ascents.ReplayUserAscents;
using System.Net.Http.Json;
using FluentAssertions;
using Xunit;

namespace AscentService.IntegrationTests.Endpoints;

[Collection(nameof(AscentServiceCollection))]
public sealed class AdminAscentsEndpointTests(AscentServiceApiFactory factory)
{
    [Fact]
    public async Task Replay_WithoutAToken_Returns401()
    {
        using HttpClient anonymous = factory.CreateClient();

        HttpResponseMessage response = await anonymous.PostAsync(ReplayRoute(Guid.CreateVersion7()), null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Replay_WithoutTheAdminRole_Returns403()
    {
        using HttpClient hiker = factory.CreateAuthenticatedClient(ApiTestHelpers.NewUserId());

        HttpResponseMessage response = await hiker.PostAsync(ReplayRoute(Guid.CreateVersion7()), null);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Replay_AsAdmin_ReportsEveryAscentOfTheUser()
    {
        Guid userId = ApiTestHelpers.NewUserId();
        using HttpClient owner = await factory.CreateConfirmedClientAsync(userId);
        await owner.RegisterAscentAsync(NewAscentBody());
        await owner.RegisterAscentAsync(NewAscentBody());

        using HttpClient admin = factory.CreateAdminClient(ApiTestHelpers.NewUserId());
        HttpResponseMessage response = await admin.PostAsync(ReplayRoute(userId), null);

        AscentReplayResponse? replay = await response.Content.ReadFromJsonAsync<AscentReplayResponse>();

        replay!.AscentsRepublished.Should().Be(2);
    }

    [Fact]
    public async Task Replay_AsAdmin_ForAUserWithoutAscents_ReportsNothing()
    {
        using HttpClient admin = factory.CreateAdminClient(ApiTestHelpers.NewUserId());

        HttpResponseMessage response = await admin.PostAsync(ReplayRoute(ApiTestHelpers.NewUserId()), null);

        AscentReplayResponse? replay = await response.Content.ReadFromJsonAsync<AscentReplayResponse>();

        replay!.AscentsRepublished.Should().Be(0);
    }

    private static string ReplayRoute(Guid userId) =>
        string.Create(CultureInfo.InvariantCulture, $"/api/admin/ascents/replay/{userId}");

    private object NewAscentBody() => new
    {
        peakId = factory.PeakCatalog.Register("Aneto", 3404).PeakId,
        ascentDate = "2026-07-01"
    };
    [Fact]
    public async Task ReplayAll_AsAdmin_Returns202AndKeepsTheOriginalRegistrationInstant()
    {
        Guid userId = ApiTestHelpers.NewUserId();
        Guid ascentId = await factory.InsertAscentDirectlyAsync(userId);
        DateTime registeredAYearAgo = new(2025, 12, 22, 9, 30, 0, DateTimeKind.Utc);
        await factory.BackdateAscentAsync(ascentId, registeredAYearAgo);
        using HttpClient admin = factory.CreateAdminClient(ApiTestHelpers.NewUserId());

        HttpResponseMessage response = await admin.PostAsync(new Uri("/api/admin/ascents/replay", UriKind.Relative), null);
        AscentReplayAllResponse? replayed = await response.Content.ReadFromJsonAsync<AscentReplayAllResponse>();
        IReadOnlyList<string> published = await factory.ReadRegisteredOutboxContentsAsync(ascentId);

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        replayed!.AscentsRepublished.Should().BeGreaterThanOrEqualTo(1);
        RegisteredAtOf(published[^1]).Should().Be(registeredAYearAgo);
    }

    [Fact]
    public async Task Register_LeavesTheRegistrationInstantEmptyForTheOutboxToFill()
    {
        Guid ascentId = await factory.InsertAscentDirectlyAsync(ApiTestHelpers.NewUserId());

        IReadOnlyList<string> published = await factory.ReadRegisteredOutboxContentsAsync(ascentId);

        RegisteredAtOf(published[0]).Should().BeNull();
    }

    [Fact]
    public async Task ReplayAll_WithoutTheAdminRole_Returns403()
    {
        using HttpClient user = factory.CreateAuthenticatedClient(ApiTestHelpers.NewUserId());

        HttpResponseMessage response = await user.PostAsync(new Uri("/api/admin/ascents/replay", UriKind.Relative), null);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private static DateTime? RegisteredAtOf(string content)
    {
        using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(content);
        System.Text.Json.JsonElement value = document.RootElement.GetProperty("registeredAtUtc");

        return value.ValueKind == System.Text.Json.JsonValueKind.Null ? null : value.GetDateTime().ToUniversalTime();
    }
}
