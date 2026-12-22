using Common.Application.Messaging;

namespace AscentService.Application.Ascents.ReplayAllAscents;

public sealed record ReplayAllAscentsCommand(int BatchSize) : ICommand<AscentReplayAllResponse>
{
    public const int DefaultBatchSize = 500;
}
