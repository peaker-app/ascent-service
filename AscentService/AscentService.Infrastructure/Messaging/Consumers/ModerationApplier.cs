using AscentService.Application.Ascents.ApplyModeration;
using AscentService.Infrastructure.Persistence;
using Common.Application.Abstractions;
using Common.Domain.Results;
using Common.Infrastructure.Persistence.Idempotency;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AscentService.Infrastructure.Messaging.Consumers;

internal sealed class ModerationApplier(
    ISender sender,
    AscentDbContext dbContext,
    IDateTimeProvider dateTimeProvider)
{
    public async Task ApplyAsync(ModerationMessage message, CancellationToken cancellationToken)
    {
        if (await dbContext.Set<ProcessedMessage>().AnyAsync(processed => processed.MessageId == message.MessageId, cancellationToken))
        {
            return;
        }

        Result result = await sender.Send(
            new ApplyModerationCommand(message.TargetType, message.TargetId, message.OwnerUserId, message.Hide),
            cancellationToken);

        if (result.IsFailure)
        {
            throw new InvalidOperationException(
                $"No se pudo aplicar la moderación sobre {message.TargetType} {message.TargetId}: {result.Error.Code}.");
        }

        dbContext.Set<ProcessedMessage>().Add(new ProcessedMessage
        {
            MessageId = message.MessageId,
            ProcessedAtUtc = dateTimeProvider.UtcNow
        });

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
