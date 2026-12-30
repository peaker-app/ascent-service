using FluentValidation;

namespace AscentService.Application.Ascents.RemoveMyCompanionTag;

internal sealed class RemoveMyCompanionTagCommandValidator : AbstractValidator<RemoveMyCompanionTagCommand>
{
    public RemoveMyCompanionTagCommandValidator()
    {
        RuleFor(command => command.AscentId).NotEmpty();
        RuleFor(command => command.UserId).NotEmpty();
    }
}
