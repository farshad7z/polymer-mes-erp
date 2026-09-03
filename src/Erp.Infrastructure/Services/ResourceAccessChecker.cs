using Erp.Application.Common.Interfaces;
using Erp.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace Erp.Infrastructure.Services;

public sealed class ResourceAccessChecker(
    IApplicationDbContext dbContext, ICurrentUserService currentUserService)
    : IResourceAccessChecker
{
    public async Task<bool> HasAccessAsync(
        ResourceType resourceType, Guid resourceId, bool requireWriteAccess, CancellationToken cancellationToken = default)
    {
        var userId = currentUserService.GetCurrentUserId();

        // چرا این‌جا false برمی‌گرده (نه Exception): طبق Result Pattern
        // پروژه — نبود کاربر لاگین‌شده یعنی «دسترسی ندارد»، یک خطای
        // Business قابل‌پیش‌بینی، نه یک استثنای سیستمی.
        if (userId is null) return false;

        return resourceType switch
        {
            ResourceType.Warehouse => await CheckWarehouseAccessAsync(userId.Value, resourceId, requireWriteAccess, cancellationToken),
            _ => false
        };
    }

    private async Task<bool> CheckWarehouseAccessAsync(
        Guid userId, Guid warehouseId, bool requireWriteAccess, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null) return false;

        // چرا این چک اول انجام می‌شود (Short-circuit): طبق سند ۲، بخش
        // ۷.۳ — Admin (HasAccessToAllWarehouses=true) نباید مجبور به
        // داشتن رکورد جداگانه برای هر انبار موجود/آینده باشد.
        if (user.HasAccessToAllWarehouses) return true;

        var access = await dbContext.UserWarehouseAccesses
            .FirstOrDefaultAsync(a => a.UserId == userId && a.WarehouseId == warehouseId, cancellationToken);

        if (access is null) return false;

        // چرا سطح ReadWrite هم برای درخواست ReadOnly کافی است (ولی نه
        // برعکس): طبق سند ۲، بخش ۷.۴ — دسترسی نوشتن، ذاتاً شامل دسترسی
        // خواندن هم می‌شود؛ ولی یک کاربر ReadOnly نباید بتواند بنویسد.
        return !requireWriteAccess || access.AccessLevel == AccessLevel.ReadWrite;
    }
}