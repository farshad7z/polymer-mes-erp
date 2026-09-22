using Erp.Application.Common.Interfaces;
using Erp.Application.Features.Inventory.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Erp.Infrastructure.Services.Inventory;

/// <summary>
/// پیاده‌سازی <see cref="IStockLevelQueryService"/> — محاسبه‌ی موجودی
/// با یک SUM مستقیم روی ستون <c>SignedQuantity</c>.
/// </summary>
/// <remarks>
/// <para><b>⚠️ چرا SUM روی SignedQuantity (نه switch روی MovementType):</b></para>
/// طبق Architecture-Deviations-Log مورد ۲۳، «جهت» هر MovementType
/// فقط یک‌بار در <c>StockMovement.Create</c> تصمیم‌گیری می‌شود و
/// به‌صورت یک عدد علامت‌دار (SignedQuantity) ذخیره می‌شود. این یعنی:
/// <list type="bullet">
/// <item>محاسبه‌ی موجودی فقط یک SUM ساده است — نه switch پیچیده.</item>
/// <item>اگر روزی MovementType جدید اضافه شود، فقط در Create تغییر می‌کند.</item>
/// <item>گزارش‌های SQL مستقیم، همان نتیجه‌ی C# را می‌دهند.</item>
/// </list>
/// </remarks>
public sealed class StockLevelQueryService(IApplicationDbContext dbContext)
    : IStockLevelQueryService
{
    /// <inheritdoc />
    public async Task<decimal> GetCurrentStockAsync(
        Guid productId,
        Guid warehouseId,
        CancellationToken cancellationToken = default)
    {
        // Global Query Filter (در ErpDbContext) به‌طور خودکار شرط
        // TenantId و IsDeleted را اعمال می‌کند — نیازی به فیلتر دستی نیست.
        return await dbContext.StockMovements
            .Where(m => m.ProductId == productId && m.WarehouseId == warehouseId)
            .SumAsync(m => m.SignedQuantity, cancellationToken);
    }
}