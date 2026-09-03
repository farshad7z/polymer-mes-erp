using FluentValidation;

namespace Erp.Application.Features.Core.Users.CreateUser;

public sealed class CreateUserValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserValidator()
    {
        RuleFor(x => x.Username)
            .NotEmpty().WithMessage("نام کاربری نمی‌تواند خالی باشد.")
            .MaximumLength(100).WithMessage("نام کاربری نباید بیشتر از ۱۰۰ کاراکتر باشد.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("رمز عبور نمی‌تواند خالی باشد.")
            .MinimumLength(8).WithMessage("رمز عبور باید حداقل ۸ کاراکتر باشد.");

        RuleFor(x => x.FirstName)
            .NotEmpty().WithMessage("نام نمی‌تواند خالی باشد.")
            .MaximumLength(100).WithMessage("نام نباید بیشتر از ۱۰۰ کاراکتر باشد.");

        RuleFor(x => x.LastName)
            .NotEmpty().WithMessage("نام‌خانوادگی نمی‌تواند خالی باشد.")
            .MaximumLength(100).WithMessage("نام‌خانوادگی نباید بیشتر از ۱۰۰ کاراکتر باشد.");

        RuleFor(x => x.Email)
            .EmailAddress().WithMessage("فرمت ایمیل نامعتبر است.")
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.RoleIds)
            .NotEmpty().WithMessage("حداقل یک نقش باید به کاربر تخصیص داده شود.");
    }
}