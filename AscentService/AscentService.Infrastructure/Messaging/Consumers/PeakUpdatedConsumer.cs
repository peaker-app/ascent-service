using AscentService.Application.Ascents.SyncPeakName;
using AscentService.Infrastructure.ExternalServices;
using AscentService.Infrastructure.Persistence;
using Common.Application.Abstractions;
using Common.Contracts.Peaks;
using Common.Domain.Results;
using Common.Infrastructure.Persistence.Idempotency;
using MassTransit;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace AscentService.Infrastructure.Messaging.Consumers;

internal sealed class PeakUpdatedConsumer(
    ISender sender,
    AscentDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IMemoryCache cache) : IConsumer<PeakUpdated>
{
    public async Task Consume(ConsumeContext<PeakUpdated> context)
    {
        PeakUpdated message = context.Message;
        CancellationToken cancellationToken = context.CancellationToken;

        CachingPeakCatalog.Evict(cache, message.PeakId);

        if (await IsAlreadyProcessedAsync(message.MessageId, cancellationToken))
        {
            return;
        }

        Result result = await sender.Send(
            new SyncPeakNameCommand(message.PeakId, message.Name, message.AltitudeM), cancellationToken);

        if (result.IsFailure)
        {
            throw new InvalidOperationException(
                $"No se pudo sincronizar el pico {message.PeakId}: {result.Error.Code}.");
        }

        dbContext.Set<ProcessedMessage>().Add(new ProcessedMessage
        {
            MessageId = message.MessageId,
            ProcessedAtUtc = dateTimeProvider.UtcNow
        });

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private Task<bool> IsAlreadyProcessedAsync(Guid messageId, CancellationToken cancellationToken) =>
        dbContext.Set<ProcessedMessage>().AnyAsync(message => message.MessageId == messageId, cancellationToken);
}
