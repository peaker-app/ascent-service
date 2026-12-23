using Common.Application.Messaging;

namespace AscentService.Application.Ascents.ApplyModeration;

public sealed record ApplyModerationCommand(string TargetType, Guid TargetId, Guid OwnerUserId, bool Hide) : ICommand
{
    public const string AscentTarget = "Ascent";

    public const string PhotoTarget = "Photo";
}
