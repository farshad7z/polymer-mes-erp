using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Core.Licensing.ApplyLicense;

/// <remarks>
/// چرا این Handler بسیار کوتاه است (فقط یک فراخوانی): تمام منطق پیچیده در
/// ILicenseValidationService متمرکز است — این Handler فقط نقش «دروازه‌ی
/// ورودی HTTP» را دارد که ورودی را می‌گیرد، سرویس را صدا می‌زند، و خروجی
/// را به فرمت Result Pattern استاندارد پروژه تبدیل می‌کند.
/// </remarks>
public sealed class ApplyLicenseHandler(
    ILicenseValidationService licenseValidationService, ITenantProvider tenantProvider)
    : IRequestHandler<ApplyLicenseCommand, Result<ApplyLicenseResponse>>
{
    public async Task<Result<ApplyLicenseResponse>> Handle(
        ApplyLicenseCommand request, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.GetCurrentTenantId();

        var result = await licenseValidationService.ApplyLicenseAsync(
            tenantId, request.LicenseToken, cancellationToken);

        return result.IsSuccess
            ? Result<ApplyLicenseResponse>.Success(new ApplyLicenseResponse(result.ValidatedPlanName!))
            : Result<ApplyLicenseResponse>.Failure(result.ErrorMessage!);
    }
}