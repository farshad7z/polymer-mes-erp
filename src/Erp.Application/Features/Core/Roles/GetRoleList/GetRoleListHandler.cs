using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Core.Roles.GetRoleList;

public sealed class GetRoleListHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetRoleListQuery, Result<List<RoleListItemDto>>>
{
    public async Task<Result<List<RoleListItemDto>>> Handle(
        GetRoleListQuery request, CancellationToken cancellationToken)
    {
        // چرا این کوئری از Join مستقیم استفاده می‌کند (نه بارگذاری کامل هر
        // Role با یک Navigation Property به RolePermission): طبق تصمیم
        // سند ۲ (Handler ها مستقیم با DbContext کار می‌کنند، بدون لایه
        // Repository)، این کوئری تنها ستون‌های لازم (شمارش، نه کل رکورد) را
        // مستقیماً از دیتابیس می‌خواهد — کارآمدتر از بارگذاری کامل تمام
        // RolePermission ها به حافظه و شمارش دستی در سمت سرور.
        var roles = await dbContext.Roles
            .Select(r => new RoleListItemDto(
                r.Id,
                r.Name,
                r.IsSystemRole,
                dbContext.RolePermissions.Count(rp => rp.RoleId == r.Id)))
            .OrderBy(r => r.Name)
            .ToListAsync(cancellationToken);

        return Result<List<RoleListItemDto>>.Success(roles);
    }
}