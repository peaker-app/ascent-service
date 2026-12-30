namespace AscentService.Infrastructure.Messaging.Consumers;

internal sealed record ModerationMessage(Guid MessageId, string TargetType, Guid TargetId, Guid OwnerUserId, bool Hide);
