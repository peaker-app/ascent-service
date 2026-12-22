using AscentService.Domain.Ascents;
using Common.Application.Abstractions;
using Common.Application.Messaging;
using Common.Domain.Results;

namespace AscentService.Application.Ascents.ReplayAllAscents;

internal sealed class ReplayAllAscentsCommandHandler(
    IAscentRepository ascentRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<ReplayAllAscentsCommand, AscentReplayAllResponse>
{
    public async Task<Result<AscentReplayAllResponse>> Handle(
        ReplayAllAscentsCommand command,
        CancellationToken cancellationToken)
    {
        int republished = 0;
        Guid? lastId = null;
        IReadOnlyList<Ascent> batch;

        do
        {
            batch = await ascentRepository.GetBatchAfterAsync(lastId, command.BatchSize, cancellationToken);
            republished += await RepublishAsync(batch, cancellationToken);
            lastId = batch.Count > 0 ? batch[^1].Id : lastId;
        }
        while (batch.Count == command.BatchSize);

        return new AscentReplayAllResponse(republished);
    }

    private async Task<int> RepublishAsync(IReadOnlyList<Ascent> batch, CancellationToken cancellationToken)
    {
        foreach (Ascent ascent in batch)
        {
            ascent.Republish();
        }

        if (batch.Count > 0)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return batch.Count;
    }
}
