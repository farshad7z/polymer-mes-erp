using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Erp.Application.Features.Core.Permissions.GetPermissionsGroupedByModule;

/// <remarks>
/// چرا این Query کش می‌شود (پاسخ به پیشنهاد #۹ ChatGPT): لیست Permission
/// های سیستم فقط با Deploy یک نسخه‌ی جدید کد (که Seeder جدید اجرا می‌کند)
/// تغییر می‌کند، هرگز در زمان اجرا توسط کاربر — این دقیقاً تعریف یک داده‌ی
/// «ایمن برای Cache طولانی‌مدت» است.
///
/// چرا IMemoryCache (نه Redis، طبق هشدار «از Overengineering دوری کن»):
/// طبق معماری Modular Monolith تک‌نمونه‌ای این پروژه (سند ۱، بخش ۴)، فقط
/// یک نمونه از Erp.Api در حال اجراست؛ Redis برای هماهنگی Cache بین چند
/// نمونه‌ی سرور لازم است که فعلاً نداریم — اضافه‌کردنش الان، پیچیدگی
/// عملیاتی بدون فایده‌ی واقعی اضافه می‌کرد.
///
/// چرا کلید Cache شامل TenantId نیست: Permission ها سراسری و مشترک بین
/// همه Tenant ها هستند (طبق سند ۲، بخش ۵)، پس یک Cache مشترک برای کل
/// برنامه کافی و صحیح است.
/// </remarks>
public sealed class GetPermissionsGroupedByModuleHandler(
    IApplicationDbContext dbContext, IMemoryCache cache)
    : IRequestHandler<GetPermissionsGroupedByModuleQuery, Result<List<PermissionModuleGroupDto>>>
{
    private const string CacheKey = "permissions_grouped_by_module";

    public async Task<Result<List<PermissionModuleGroupDto>>> Handle(
        GetPermissionsGroupedByModuleQuery request, CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(CacheKey, out List<PermissionModuleGroupDto>? cached) && cached is not null)
        {
            return Result<List<PermissionModuleGroupDto>>.Success(cached);
        }

        var allPermissions = await dbContext.Permissions
            .OrderBy(p => p.Module).ThenBy(p => p.Code)
            .ToListAsync(cancellationToken);

        var grouped = allPermissions
            .GroupBy(p => p.Module)
            .Select(g => new PermissionModuleGroupDto(
                g.Key, g.Select(p => new PermissionItemDto(p.Id, p.Code, p.Description)).ToList()))
            .ToList();

        // چرا SlidingExpiration به‌جای AbsoluteExpiration: این داده تقریباً
        // هرگز تغییر نمی‌کند، پس نیازی به یک انقضای زمانی سخت‌گیرانه نیست؛
        // اگر واقعاً یک Permission جدید با Deploy اضافه شد، Restart شدن
        // خود برنامه (که همراه هر Deploy اتفاق می‌افتد) به‌طور طبیعی Cache
        // را هم پاک می‌کند — نیازی به یک مکانیزم Invalidation پیچیده نیست.
        cache.Set(CacheKey, grouped, new MemoryCacheEntryOptions
        {
            SlidingExpiration = TimeSpan.FromHours(1)
        });

        return Result<List<PermissionModuleGroupDto>>.Success(grouped);
    }
}