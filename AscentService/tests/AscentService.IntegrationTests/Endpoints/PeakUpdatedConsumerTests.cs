using AscentService.Domain.Ascents;
using Common.Contracts.Peaks;
using FluentAssertions;
using Xunit;

namespace AscentService.IntegrationTests.Endpoints;

[Collection(nameof(AscentServiceCollection))]
public sealed class PeakUpdatedConsumerTests(AscentServiceApiFactory factory)
{
    [Fact]
    public async Task Consume_WithACorrectedAltitude_UpdatesTheDenormalisedAltitude()
    {
        PeakSnapshot peak = factory.PeakCatalog.Register("Pyramid Peak", 14025);
        using HttpClient owner = await factory.CreateConfirmedClientAsync(ApiTestHelpers.NewUserId());
        Guid ascentId = await owner.RegisterAscentAsync(new { peakId = peak.PeakId, ascentDate = "2026-07-01" });

        await factory.PublishPeakUpdatedAsync(UpdateOf(peak, 4275));

        bool synchronised = await factory.WaitForPeakAltitudeAsync(ascentId, 4275);

        synchronised.Should().BeTrue();
    }

    [Fact]
    public async Task Consume_WithADuplicatedMessage_AppliesItOnce()
    {
        PeakSnapshot peak = factory.PeakCatalog.Register("Pyramid Peak", 14025);
        using HttpClient owner = await factory.CreateConfirmedClientAsync(ApiTestHelpers.NewUserId());
        Guid ascentId = await owner.RegisterAscentAsync(new { peakId = peak.PeakId, ascentDate = "2026-07-01" });

        PeakUpdated message = UpdateOf(peak, 4275);
        await factory.PublishPeakUpdatedAsync(message);
        await factory.WaitForPeakAltitudeAsync(ascentId, 4275);

        await factory.PublishPeakUpdatedAsync(message);
        await Task.Delay(TimeSpan.FromSeconds(2));

        int? altitude = await factory.ReadPeakAltitudeAsync(ascentId);

        altitude.Should().Be(4275);
    }

    private static PeakUpdated UpdateOf(PeakSnapshot peak, int altitudeMeters) => new()
    {
        MessageId = Guid.CreateVersion7(),
        PeakId = peak.PeakId,
        Name = peak.Name,
        AltitudeM = altitudeMeters,
        CountryCode = "US",
        OccurredAtUtc = DateTime.UtcNow
    };
}
