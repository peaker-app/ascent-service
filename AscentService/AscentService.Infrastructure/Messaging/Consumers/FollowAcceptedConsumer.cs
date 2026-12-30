using AscentService.Infrastructure.ExternalServices;
using Common.Contracts.Social;
using MassTransit;
using Microsoft.Extensions.Caching.Memory;

namespace AscentService.Infrastructure.Messaging.Consumers;

internal sealed class FollowAcceptedConsumer(IMemoryCache cache) : IConsumer<FollowAccepted>
{
    public Task Consume(ConsumeContext<FollowAccepted> context)
    {
        CachingRelationshipDirectory.Evict(cache, context.Message.FollowerId, context.Message.FolloweeId);

        return Task.CompletedTask;
    }
}
