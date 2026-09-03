using FluentValidation;

namespace Erp.Application.Features.Core.Users.DeactivateUser;

public sealed class DeactivateUserValidator : AbstractValidator<DeactivateUserCommand>
{
    public DeactivateUserValidator()
    {
        RuleFor(x => x.UserId).NotEmpty().WithMessage("شناسه کاربر نمی‌تواند خالی باشد.");
        ;
    }
}