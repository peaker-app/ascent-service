using AscentService.Infrastructure.Messaging.Consumers;
using FluentAssertions;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AscentService.IntegrationTests.Messaging;

[Collection(nameof(AscentServiceCollection))]
public sealed class PeakUpdatedEndpointTests(AscentServiceApiFactory factory)
{
    [Fact]
    public void PeakUpdatedConsumer_ListensOnAQueueThatOutlivesTheProcess() =>
        IsTemporary<PeakUpdatedConsumer>().Should().BeFalse();

    [Fact]
    public void PeakCacheEvictionConsumer_ListensOnAQueuePerInstance() =>
        IsTemporary<PeakCacheEvictionConsumer>().Should().BeTrue();

    private bool IsTemporary<TConsumer>()
        where TConsumer : class, IConsumer =>
        factory.Services.GetService<IEndpointDefinition<TConsumer>>() is { IsTemporary: true };
}
