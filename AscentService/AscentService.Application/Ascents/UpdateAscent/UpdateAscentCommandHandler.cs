using AscentService.Application.Ascents.Access;
using AscentService.Domain.Ascents;
using Common.Application.Abstractions;
using Common.Application.Messaging;
using Common.Domain.Results;

namespace AscentService.Application.Ascents.UpdateAscent;

internal sealed class UpdateAscentCommandHandler(
    IAscentRepository ascentRepository,
    CompanionAccess companionAccess,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<UpdateAscentCommand>
{
    public async Task<Result> Handle(UpdateAscentCommand command, CancellationToken cancellationToken)
    {
        Ascent? ascent = await ascentRepository.GetByIdAsync(command.AscentId, cancellationToken);

        if (ascent is null || !ascent.IsOwnedBy(command.UserId))
        {
            return Result.Failure(AscentErrors.NotFound(command.AscentId));
        }

        Result<IReadOnlyList<Guid>?> companions = await ResolveCompanionsAsync(ascent, command, cancellationToken);

        if (companions.IsFailure)
        {
            return companions;
        }

        Result amendment = ascent.Amend(
            command.ToDetails(), LatestLocalDate.At(dateTimeProvider.UtcNow), companions.Value);

        if (amendment.IsFailure)
        {
            return amendment;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    private async Task<Result<IReadOnlyList<Guid>?>> ResolveCompanionsAsync(
        Ascent ascent,
        UpdateAscentCommand command,
        CancellationToken cancellationToken)
    {
        if (command.CompanionIds is not { } requested)
        {
            return Result.Success<IReadOnlyList<Guid>?>(null);
        }

        Result check = Ascent.CheckCompanions(requested.Distinct().Count(), command.Visibility);

        if (check.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>?>(check.Error);
        }

        Result<IReadOnlyList<Guid>> newcomers = await companionAccess.EligibleAsync(
            ascent.UserId, requested.Except(ascent.CompanionIds), cancellationToken);

        return newcomers.IsFailure
            ? Result.Failure<IReadOnlyList<Guid>?>(newcomers.Error)
            : Result.Success<IReadOnlyList<Guid>?>([.. requested.Intersect(ascent.CompanionIds), .. newcomers.Value]);
    }
}
