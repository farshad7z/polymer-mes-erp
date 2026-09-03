using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Core.Tenants.GetTenantListForLogin;

public sealed class GetTenantListForLoginHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetTenantListForLoginQuery, Result<List<TenantOptionDto>>>
{
    public async Task<Result<List<TenantOptionDto>>> Handle(
        GetTenantListForLoginQuery request, CancellationToken cancellationToken)
    {
        // چرا فقط IsActive=true نمایش داده می‌شود: طبق سناریوی
        // Tenant.Deactivate() (سند ۲) — یک شرکت غیرفعال (مثلاً به‌خاطر عدم
        // پرداخت) نباید حتی در لیست انتخاب هم دیده شود، تا کاربرانش گیج
        // نشوند که چرا انتخابش می‌کنند ولی بعداً با خطای «حساب غیرفعال است» مواجه می‌شوند.
        var tenants = await dbContext.Tenants
            .Where(t => t.IsActive)
            .OrderBy(t => t.CompanyName)
            .Select(t => new TenantOptionDto(t.Id, t.CompanyName))
            .ToListAsync(cancellationToken);

        return Result<List<TenantOptionDto>>.Success(tenants);
    }
}