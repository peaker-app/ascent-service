using AscentService.Infrastructure.ExternalServices;
using Common.Contracts.Peaks;
using MassTransit;
using Microsoft.Extensions.Caching.Memory;

namespace AscentService.Infrastructure.Messaging.Consumers;

internal sealed class PeakCacheEvictionConsumer(IMemoryCache cache) : IConsumer<PeakUpdated>
{
    public Task Consume(ConsumeContext<PeakUpdated> context)
    {
        CachingPeakCatalog.Evict(cache, context.Message.PeakId);

        return Task.CompletedTask;
    }
}
