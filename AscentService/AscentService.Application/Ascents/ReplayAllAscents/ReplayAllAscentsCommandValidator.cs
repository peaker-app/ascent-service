using FluentValidation;

namespace AscentService.Application.Ascents.ReplayAllAscents;

internal sealed class ReplayAllAscentsCommandValidator : AbstractValidator<ReplayAllAscentsCommand>
{
    public const int MaxBatchSize = 2000;

    public ReplayAllAscentsCommandValidator() =>
        RuleFor(command => command.BatchSize).InclusiveBetween(1, MaxBatchSize);
}
