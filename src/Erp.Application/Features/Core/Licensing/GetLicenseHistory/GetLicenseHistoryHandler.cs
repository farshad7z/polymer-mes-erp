using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Core.Licensing.GetLicenseHistory;

/// <remarks>
/// چرا این Query به تنهایی حساس نیست که RawTokenText را برنمی‌گرداند: طبق
/// اصل حداقل افشا (Least Exposure) — کاربر Admin نیازی به دیدن متن خام JWT
/// در UI ندارد، فقط خلاصه‌ی وضعیت؛ متن خام فقط برای حسابرسی داخلی (سند
/// ۱۴، بخش ۴) در دیتابیس نگه‌داری می‌شود.
/// </remarks>
public sealed class GetLicenseHistoryHandler(IApplicationDbContext dbContext, ITenantProvider tenantProvider)
    : IRequestHandler<GetLicenseHistoryQuery, Result<List<LicenseHistoryItemDto>>>
{
    public async Task<Result<List<LicenseHistoryItemDto>>> Handle(
        GetLicenseHistoryQuery request, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.GetCurrentTenantId();

        var installation = await dbContext.LicenseInstallations
            .FirstOrDefaultAsync(li => li.TenantId == tenantId, cancellationToken);

        if (installation is null)
            return Result<List<LicenseHistoryItemDto>>.Success([]);

        var history = await dbContext.LicenseGrants
            .Where(g => g.LicenseInstallationId == installation.Id)
            .OrderByDescending(g => g.AppliedAt)
            .Select(g => new LicenseHistoryItemDto(
                g.AppliedAt,
                g.Status.ToString(),
                g.Status == Erp.Domain.Entities.Core.LicenseGrantStatus.Applied ? g.ValidatedPlan.ToString() : null,
                g.RejectionReason))
            .ToListAsync(cancellationToken);

        return Result<List<LicenseHistoryItemDto>>.Success(history);
    }
}