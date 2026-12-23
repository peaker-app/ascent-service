using Common.Contracts.Moderation;
using MassTransit;

namespace AscentService.Infrastructure.Messaging.Consumers;

internal sealed class ContentHiddenConsumer(ModerationApplier applier) : IConsumer<ContentHidden>
{
    public Task Consume(ConsumeContext<ContentHidden> context) =>
        applier.ApplyAsync(
            new ModerationMessage(
                context.Message.MessageId,
                context.Message.TargetType,
                context.Message.TargetId,
                context.Message.OwnerUserId,
                Hide: true),
            context.CancellationToken);
}
