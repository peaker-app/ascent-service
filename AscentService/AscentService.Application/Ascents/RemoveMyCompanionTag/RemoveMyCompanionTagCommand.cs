using Common.Application.Messaging;

namespace AscentService.Application.Ascents.RemoveMyCompanionTag;

public sealed record RemoveMyCompanionTagCommand(Guid AscentId, Guid UserId) : ICommand;
