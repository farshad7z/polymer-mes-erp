using FluentValidation;

namespace Erp.Application.Features.Core.Auth.RefreshTokenCommand;

public sealed class RefreshTokenValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenValidator()
    {
        RuleFor(x => x.RefreshTokenPlainText).NotEmpty();
    }
}