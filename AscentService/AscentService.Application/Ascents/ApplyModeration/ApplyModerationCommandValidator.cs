using FluentValidation;

namespace AscentService.Application.Ascents.ApplyModeration;

internal sealed class ApplyModerationCommandValidator : AbstractValidator<ApplyModerationCommand>
{
    public ApplyModerationCommandValidator()
    {
        RuleFor(command => command.TargetType).NotEmpty();
        RuleFor(command => command.TargetId).NotEmpty();
        RuleFor(command => command.OwnerUserId).NotEmpty();
    }
}
