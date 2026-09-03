using FluentValidation;

namespace Erp.Application.Features.Core.Users.AssignRole;

public sealed class AssignRoleValidator : AbstractValidator<AssignRoleCommand>
{
    public AssignRoleValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty().WithMessage("شناسه کاربر نمی‌تواند خالی باشد.");

        RuleFor(x => x.RoleId)
            .NotEmpty().WithMessage("شناسه نقش نمی‌تواند خالی باشد.");
    }
}