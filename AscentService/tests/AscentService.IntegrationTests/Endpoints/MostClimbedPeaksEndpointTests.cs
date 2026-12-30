using System.Net;
using System.Net.Http.Json;
using AscentService.Application.Ascents.ListMostClimbedPeaks;
using AscentService.Domain.Ascents;
using Common.API.Responses;
using Common.Contracts.Users;
using FluentAssertions;
using Xunit;

namespace AscentService.IntegrationTests.Endpoints;

[Collection(nameof(AscentServiceCollection))]
public sealed class MostClimbedPeaksEndpointTests(AscentServiceApiFactory factory)
{
    private const string Route = "/api/ascents/peaks/most-climbed?page=1&size=100";

    [Fact]
    public async Task MostClimbed_CountsOnlyThePublicAscentsOfEachPeak()
    {
        PeakSnapshot peak = factory.PeakCatalog.Register("Teide", 3715);
        await RegisterAscentsAsync(peak, AscentVisibility.Public, times: 3);
        await RegisterAscentsAsync(peak, AscentVisibility.Private, times: 2);

        MostClimbedPeakResponse? entry = (await ReadRankingAsync()).SingleOrDefault(item => item.PeakId == peak.PeakId);

        entry.Should().BeEquivalentTo(new MostClimbedPeakResponse(peak.PeakId, "Teide", 3715, AscentCount: 3));
    }

    [Fact]
    public async Task MostClimbed_LeavesOutTheFollowersOnlyAscents()
    {
        PeakSnapshot peak = factory.PeakCatalog.Register("Mulhacén", 3479);
        await RegisterAscentsAsync(peak, AscentVisibility.Public, times: 1);
        await RegisterAscentsAsync(peak, AscentVisibility.FollowersOnly, times: 2);

        MostClimbedPeakResponse? entry = (await ReadRankingAsync()).SingleOrDefault(item => item.PeakId == peak.PeakId);

        entry!.AscentCount.Should().Be(1);
    }

    [Fact]
    public async Task MostClimbed_AfterTurningTheOnlyAscentFollowersOnly_DropsThePeak()
    {
        PeakSnapshot peak = factory.PeakCatalog.Register("Veleta", 3396);
        using HttpClient climber = await factory.CreateConfirmedClientAsync(ApiTestHelpers.NewUserId());
        Guid ascentId = await climber.RegisterAscentAsync(new
        {
            peakId = peak.PeakId,
            ascentDate = "2026-07-01",
            visibility = nameof(AscentVisibility.Public)
        });

        await climber.PutAsJsonAsync(
            ApiTestHelpers.AscentRoute(ascentId),
            new { ascentDate = "2026-07-01", visibility = nameof(AscentVisibility.FollowersOnly) });

        (await ReadRankingAsync()).Should().NotContain(item => item.PeakId == peak.PeakId);
    }

    [Fact]
    public async Task MostClimbed_RanksThePeaksByTheirNumberOfAscents()
    {
        PeakSnapshot busier = factory.PeakCatalog.Register("Mulhacén", 3479);
        PeakSnapshot quieter = factory.PeakCatalog.Register("Veleta", 3396);
        await RegisterAscentsAsync(quieter, AscentVisibility.Public, times: 4);
        await RegisterAscentsAsync(busier, AscentVisibility.Public, times: 5);

        List<Guid> order = [.. (await ReadRankingAsync()).Select(item => item.PeakId)];

        order.IndexOf(busier.PeakId).Should().BeLessThan(order.IndexOf(quieter.PeakId));
    }

    [Fact]
    public async Task MostClimbed_IgnoresTheLeftoverAscentsOfADeletedAccount()
    {
        PeakSnapshot peak = factory.PeakCatalog.Register("Almanzor", 2591);
        await RegisterAscentsAsync(peak, AscentVisibility.Public, times: 3);
        Guid deletedUserId = await GivenADeletedUserAsync();
        await factory.InsertAscentDirectlyAsync(deletedUserId, onPeak: peak);

        MostClimbedPeakResponse? entry = (await ReadRankingAsync()).SingleOrDefault(item => item.PeakId == peak.PeakId);

        entry!.AscentCount.Should().Be(3);
    }

    [Fact]
    public async Task MostClimbed_WithASizeOverTheLimit_Returns400()
    {
        using HttpClient visitor = factory.CreateClient();

        HttpResponseMessage response = await visitor.GetAsync("/api/ascents/peaks/most-climbed?size=101");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private async Task RegisterAscentsAsync(PeakSnapshot peak, AscentVisibility visibility, int times)
    {
        foreach (int _ in Enumerable.Range(0, times))
        {
            using HttpClient climber = await factory.CreateConfirmedClientAsync(ApiTestHelpers.NewUserId());
            await climber.RegisterAscentAsync(new
            {
                peakId = peak.PeakId,
                ascentDate = "2026-07-01",
                visibility = visibility.ToString()
            });
        }
    }

    private async Task<Guid> GivenADeletedUserAsync()
    {
        Guid userId = ApiTestHelpers.NewUserId();
        await factory.PublishUserDeletedAsync(new UserDeleted
        {
            MessageId = Guid.CreateVersion7(),
            UserId = userId,
            OccurredAtUtc = DateTime.UtcNow
        });
        await factory.WaitForUserTombstoneAsync(userId);

        return userId;
    }

    private async Task<IReadOnlyList<MostClimbedPeakResponse>> ReadRankingAsync()
    {
        using HttpClient visitor = factory.CreateClient();
        PagedResponse<MostClimbedPeakResponse>? page =
            await visitor.GetFromJsonAsync<PagedResponse<MostClimbedPeakResponse>>(Route);

        return page!.Items;
    }
}
