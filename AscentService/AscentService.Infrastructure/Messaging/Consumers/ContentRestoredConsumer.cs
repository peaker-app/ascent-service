using Common.Contracts.Moderation;
using MassTransit;

namespace AscentService.Infrastructure.Messaging.Consumers;

internal sealed class ContentRestoredConsumer(ModerationApplier applier) : IConsumer<ContentRestored>
{
    public Task Consume(ConsumeContext<ContentRestored> context) =>
        applier.ApplyAsync(
            new ModerationMessage(
                context.Message.MessageId,
                context.Message.TargetType,
                context.Message.TargetId,
                context.Message.OwnerUserId,
                Hide: false),
            context.CancellationToken);
}
