using AscentService.Infrastructure.Maintenance;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace AscentService.IntegrationTests.Configuration;

[Collection(nameof(AscentServiceCollection))]
public sealed class TimeSpanSettingsTests(AscentServiceApiFactory factory)
{
    private static readonly TimeSpan OneDay = TimeSpan.FromHours(24);

    [Fact]
    public void PhotoSweep_FromAppSettings_RunsDailyWithATwentyFourHourRetention()
    {
        PhotoSweepOptions sweep = factory.Services.GetRequiredService<IOptions<PhotoSweepOptions>>().Value;

        sweep.Should().BeEquivalentTo(new { Interval = OneDay, Retention = OneDay });
    }
}
