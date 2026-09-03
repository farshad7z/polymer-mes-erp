using FluentValidation;

namespace Erp.Application.Features.Core.Licensing.ApplyLicense;

public sealed class ApplyLicenseValidator : AbstractValidator<ApplyLicenseCommand>
{
    public ApplyLicenseValidator()
    {
        RuleFor(x => x.LicenseToken).NotEmpty().WithMessage("متن فایل لایسنس نمی‌تواند خالی باشد.");
    }
}