using FluentValidation;

namespace Erp.Application.Features.Core.Tenants.RegisterTenant;

public sealed class RegisterTenantValidator : AbstractValidator<RegisterTenantCommand>
{
    public RegisterTenantValidator()
    {
        RuleFor(x => x.CompanyName)
            .NotEmpty().WithMessage("نام شرکت الزامی است.")
            .MaximumLength(200);

        RuleFor(x => x.Subdomain)
            .NotEmpty().WithMessage("زیردامنه الزامی است.")
            .MaximumLength(50)
            // چرا این Regex: زیردامنه در URL استفاده می‌شود، پس فقط حروف
            // کوچک انگلیسی، عدد، و خط تیره مجاز است — کاراکترهای دیگر
            // (فاصله، حروف فارسی، علامت) در URL مشکل ایجاد می‌کنند.
            .Matches("^[a-z0-9-]+$").WithMessage("زیردامنه فقط می‌تواند شامل حروف کوچک انگلیسی، عدد، و خط تیره باشد.");

        RuleFor(x => x.DefaultCurrencyCode)
            .NotEmpty()
            .Length(3).WithMessage("کد ارز باید مطابق ISO 4217 و ۳ حرفی باشد.");

        RuleFor(x => x.AdminUsername)
            .NotEmpty().WithMessage("نام کاربری مدیر الزامی است.")
            .MaximumLength(100);

        RuleFor(x => x.AdminPassword)
            .NotEmpty()
            // چرا حداقل ۸ کاراکتر (طبق سند ۷، بخش ۲): حداقل استاندارد رایج
            // برای مقاومت در برابر حمله Brute-force ساده.
            .MinimumLength(8).WithMessage("رمز عبور باید حداقل ۸ کاراکتر باشد.");

        RuleFor(x => x.AdminFirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.AdminLastName).NotEmpty().MaximumLength(100);
    }
}