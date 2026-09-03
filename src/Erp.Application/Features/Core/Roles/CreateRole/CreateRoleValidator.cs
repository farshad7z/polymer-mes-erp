using FluentValidation;

namespace Erp.Application.Features.Core.Roles.CreateRole;

public sealed class CreateRoleValidator : AbstractValidator<CreateRoleCommand>
{
    public CreateRoleValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("نام نقش الزامی است.")
            .MaximumLength(100);
    }
}