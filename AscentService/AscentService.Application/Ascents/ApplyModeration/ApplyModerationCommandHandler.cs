using AscentService.Domain.Ascents;
using Common.Application.Abstractions;
using Common.Application.Messaging;
using Common.Domain.Results;

namespace AscentService.Application.Ascents.ApplyModeration;

internal sealed class ApplyModerationCommandHandler(IAscentRepository ascentRepository, IUnitOfWork unitOfWork)
    : ICommandHandler<ApplyModerationCommand>
{
    public async Task<Result> Handle(ApplyModerationCommand command, CancellationToken cancellationToken)
    {
        Ascent? ascent = await FindOwnedAsync(command, cancellationToken);

        if (ascent is null)
        {
            return Result.Success();
        }

        Moderate(ascent, command);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    private async Task<Ascent?> FindOwnedAsync(ApplyModerationCommand command, CancellationToken cancellationToken)
    {
        Ascent? ascent = command.TargetType switch
        {
            ApplyModerationCommand.AscentTarget => await ascentRepository.GetByIdAsync(command.TargetId, cancellationToken),
            ApplyModerationCommand.PhotoTarget => await ascentRepository.GetByPhotoIdAsync(command.TargetId, cancellationToken),
            _ => null
        };

        return ascent is not null && ascent.IsOwnedBy(command.OwnerUserId) ? ascent : null;
    }

    private static void Moderate(Ascent ascent, ApplyModerationCommand command)
    {
        if (command.TargetType == ApplyModerationCommand.PhotoTarget)
        {
            _ = command.Hide ? ascent.HidePhoto(command.TargetId) : ascent.RestorePhoto(command.TargetId);
            return;
        }

        if (command.Hide)
        {
            ascent.Hide();
            return;
        }

        ascent.Restore();
    }
}
