using AscentService.Domain.Ascents;
using Common.Application.Abstractions;
using Common.Application.Messaging;
using Common.Domain.Results;

namespace AscentService.Application.Ascents.RemoveMyCompanionTag;

internal sealed class RemoveMyCompanionTagCommandHandler(
    IAscentRepository ascentRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<RemoveMyCompanionTagCommand>
{
    public async Task<Result> Handle(RemoveMyCompanionTagCommand command, CancellationToken cancellationToken)
    {
        Ascent? ascent = await ascentRepository.GetByIdAsync(command.AscentId, cancellationToken);

        if (ascent is null || !ascent.IsCompanion(command.UserId))
        {
            return Result.Failure(AscentErrors.NotFound(command.AscentId));
        }

        ascent.RemoveCompanion(command.UserId);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
