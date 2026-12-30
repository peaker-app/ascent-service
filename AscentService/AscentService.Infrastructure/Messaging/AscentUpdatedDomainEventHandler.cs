using AscentService.Domain.Ascents;
using AscentService.Domain.Ascents.Events;
using Common.Application.Abstractions;
using Common.Contracts.Ascents;
using MassTransit;

namespace AscentService.Infrastructure.Messaging;

internal sealed class AscentUpdatedDomainEventHandler(IPublishEndpoint publishEndpoint)
    : IDomainEventHandler<AscentUpdatedDomainEvent>
{
    public Task Handle(
        AscentUpdatedDomainEvent domainEvent,
        DomainEventContext context,
        CancellationToken cancellationToken) =>
        publishEndpoint.Publish(
            new AscentUpdated
            {
                MessageId = context.MessageId,
                OccurredAtUtc = context.OccurredAtUtc,
                AscentId = domainEvent.AscentId,
                UserId = domainEvent.UserId,
                PeakId = domainEvent.PeakId,
                AscentDate = domainEvent.AscentDate,
                Visibility = domainEvent.Visibility,
                ModerationStatus = domainEvent.ModerationStatus ?? nameof(ModerationStatus.Visible),
                CompanionIds = domainEvent.CompanionIds ?? []
            },
            cancellationToken);
}
