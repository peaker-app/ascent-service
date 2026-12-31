using AscentService.Application.Abstractions;
using AscentService.Application.Ascents.Access;
using AscentService.Domain.Ascents;
using Common.Application.Abstractions;
using Common.Application.Exceptions;
using Common.Application.Messaging;
using Common.Domain.Results;

namespace AscentService.Application.Ascents.RegisterAscent;

internal sealed class RegisterAscentCommandHandler(
    IAscentRepository ascentRepository,
    IPeakCatalog peakCatalog,
    IConfirmedUserDirectory confirmedUserDirectory,
    IDeletedUserDirectory deletedUserDirectory,
    CompanionAccess companionAccess,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<RegisterAscentCommand, Guid>
{
    public async Task<Result<Guid>> Handle(RegisterAscentCommand command, CancellationToken cancellationToken)
    {
        Result eligibility = await CheckAccountAsync(command.UserId, cancellationToken);

        if (eligibility.IsFailure)
        {
            return Result.Failure<Guid>(eligibility.Error);
        }

        Ascent? alreadyRegistered = await FindAlreadyRegisteredAsync(command, cancellationToken);

        return alreadyRegistered is not null
            ? alreadyRegistered.Id
            : await RegisterNewAsync(command, cancellationToken);
    }

    private async Task<Result> CheckAccountAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (await deletedUserDirectory.IsDeletedAsync(userId, cancellationToken))
        {
            return Result.Failure(AscentErrors.AccountDeleted);
        }

        return await confirmedUserDirectory.IsConfirmedAsync(userId, cancellationToken)
            ? Result.Success()
            : Result.Failure(AscentErrors.EmailNotConfirmed);
    }

    private Task<Ascent?> FindAlreadyRegisteredAsync(
        RegisterAscentCommand command,
        CancellationToken cancellationToken) =>
        command.DeduplicationKey is { } key
            ? ascentRepository.GetByClientAscentIdAsync(command.UserId, key, cancellationToken)
            : Task.FromResult<Ascent?>(null);

    private async Task<Result<Guid>> RegisterNewAsync(
        RegisterAscentCommand command,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<Guid>> companions = await ResolveCompanionsAsync(command, cancellationToken);

        if (companions.IsFailure)
        {
            return Result.Failure<Guid>(companions.Error);
        }

        Result<PeakSnapshot> peak = await peakCatalog.GetSnapshotAsync(command.PeakId, cancellationToken);

        if (peak.IsFailure)
        {
            return Result.Failure<Guid>(peak.Error);
        }

        AscentDraft draft = new(
            command.UserId, peak.Value, command.ToDetails(), command.DeduplicationKey, companions.Value);

        Result<Ascent> ascent = Ascent.Create(draft, LatestLocalDate.At(dateTimeProvider.UtcNow));

        if (ascent.IsFailure)
        {
            return Result.Failure<Guid>(ascent.Error);
        }

        ascentRepository.Add(ascent.Value);

        return await SaveAsync(ascent.Value, command, cancellationToken);
    }

    private async Task<Result<Guid>> SaveAsync(
        Ascent ascent,
        RegisterAscentCommand command,
        CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return ascent.Id;
        }
        catch (ConcurrencyConflictException) when (command.DeduplicationKey is not null)
        {
            Ascent? winner = await FindAlreadyRegisteredAsync(command, cancellationToken);

            if (winner is null)
            {
                throw;
            }

            return winner.Id;
        }
    }

    private async Task<Result<IReadOnlyList<Guid>>> ResolveCompanionsAsync(
        RegisterAscentCommand command,
        CancellationToken cancellationToken)
    {
        Result requested = Ascent.CheckCompanions(command.CompanionIds.Distinct().Count(), command.Visibility);

        return requested.IsFailure
            ? Result.Failure<IReadOnlyList<Guid>>(requested.Error)
            : await companionAccess.EligibleAsync(command.UserId, command.CompanionIds, cancellationToken);
    }
}
