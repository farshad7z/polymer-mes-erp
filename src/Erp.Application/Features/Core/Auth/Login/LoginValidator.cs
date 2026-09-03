using FluentValidation;

namespace Erp.Application.Features.Core.Auth.Login;

public sealed class LoginValidator : AbstractValidator<LoginCommand>
{
    public LoginValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty().WithMessage("انتخاب شرکت الزامی است.");
        RuleFor(x => x.Username).NotEmpty();
        RuleFor(x => x.Password).NotEmpty();
    }
}