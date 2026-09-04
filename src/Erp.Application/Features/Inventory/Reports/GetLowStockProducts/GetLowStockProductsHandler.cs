using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Inventory.Reports.GetLowStockProducts;

/// <summary>
/// پردازشگر (Handler) برای <see cref="GetLowStockProductsQuery"/> — دریافت
/// گزارش کالاهایی که موجودی فعلی‌شان از حداقل تعیین‌شده کمتر است، با رعایت
/// کامل دسترسی‌های سطح منبع (Resource Access) مطابق با سند ۲، بخش ۷.۶ و سند ۳، بخش ۷.۵.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۶ (گزارش‌های انبار - Low Stock Report) و اصلاحات امنیتی این گفتگو:</b></para>
/// <para><b>سناریوی Business:</b></para>
/// این گزارش به مدیران انبار کمک می‌کند تا کالاهایی را شناسایی کنند که موجودی آنها
/// به زیر سطح هشدار (MinimumStockLevel) رسیده است. این گزارش باید فقط انبارهایی را
/// نمایش دهد که کاربر به آن‌ها دسترسی دارد (طبق سناریوی «سارا» در سند ۲، بخش ۷.۶).
/// <para/>
/// <b>⚠️ اصلاح امنیتی این گفتگو (رفع گپ کشف‌شده):</b>
/// نسخهٔ قبلی این Handler هیچ چک <see cref="IResourceAccessChecker"/> یا معادل آن نداشت
/// — یعنی همهٔ کاربران، صرف‌نظر از <see cref="UserWarehouseAccess"/>، کل گزارش را برای
/// <b>همهٔ</b> انبارهای شرکت می‌دیدند. این دقیقاً نقض سناریوی «سارا» (سند ۲، بخش ۷.۶
/// و سند ۳، بخش ۷.۵) بود: کاربری با دسترسی محدود به یک انبار، الان می‌توانست
/// موجودی/وضعیت انبارهای دیگر را هم ببیند — یک نشتی دادهٔ کوچک ولی واقعی.
/// <para/>
/// <b>راه‌حل:</b> دقیقاً همان الگوی <see cref="GetWarehouseListHandler"/> تکرار شد — لیست
/// انبارها قبل از ورود به حلقهٔ دوگانه، بر اساس <c>HasAccessToAllWarehouses</c> /
/// <see cref="UserWarehouseAccess"/> فیلتر می‌شود. بدین ترتیب، کاربر فقط انبارهایی را
/// در گزارش می‌بیند که به آن‌ها دسترسی دارد.
/// <para/>
/// <b>دسترسی و امنیت (طبق سند ۳، بخش ۸.۲ و سند ۲، بخش ۷.۵):</b>
/// <list type="bullet">
/// <item>این Query نیاز به مجوز <c>Permissions.Inventory.Report_View</c> دارد.</item>
/// <item>کاربر فقط انبارهایی را می‌بیند که به آن‌ها دسترسی دارد
/// (بر اساس <see cref="UserWarehouseAccess"/> در این Handler بررسی می‌شود).</item>
/// <item>Tenant Isolation توسط Global Query Filter تضمین می‌شود.</item>
/// </list>
/// <para/>
/// <b>معماری و Performance:</b>
/// <list type="bullet">
/// <item>از <see cref="AsNoTracking"/> برای تمام کوئری‌ها استفاده شده است (چون این یک Query خالص است).</item>
/// <item>موجودی‌ها با یک <c>GroupBy</c> روی <see cref="StockMovement"/> و <c>SUM(SignedQuantity)</c>
/// در یک کوئری SQL محاسبه می‌شوند (بدون N+1).</item>
/// <item>از <see cref="Dictionary{TKey,TValue}"/> برای جستجوی O(1) موجودی هر ترکیب (Product, Warehouse) استفاده شده است.</item>
/// <item>در صورت افزایش تعداد کالاها به بیش از ۵۰٬۰۰۰ رکورد، نیاز به صفحه‌بندی یا جستجوی تدریجی خواهد بود.</item>
/// </list>
/// </remarks>
public sealed class GetLowStockProductsHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUserService)
    : IRequestHandler<GetLowStockProductsQuery, Result<List<LowStockItemDto>>>
{
    /// <summary>
    /// اجرای منطق دریافت گزارش کالاهای کم‌موجود با رعایت دسترسی‌های سطح منبع.
    /// </summary>
    /// <param name="request">درخواست (Query) بدون پارامتر</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="Result{T}.Success"/> با لیستی از <see cref="LowStockItemDto"/>.
    /// در صورت شکست: <see cref="Result{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    public async Task<Result<List<LowStockItemDto>>> Handle(
        GetLowStockProductsQuery request,
        CancellationToken cancellationToken)
    {
        // ================================================================
        // مرحله ۱: دریافت کاربر جاری و بررسی احراز هویت
        // ================================================================
        // ⚠️ اگر کاربر احراز هویت نشده باشد، لیست خالی بازگردانده می‌شود (نه خطا)
        // تا تجربهٔ کاربری بهتری داشته باشد.
        // ================================================================
        var userId = currentUserService.GetCurrentUserId();
        if (userId is null)
            return Result<List<LowStockItemDto>>.Success([]);

        var user = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
            return Result<List<LowStockItemDto>>.Success([]);

        // ================================================================
        // مرحله ۲: محاسبهٔ موجودی فعلی برای تمام ترکیب‌های (Product, Warehouse)
        // ================================================================
        // ⚠️ این کوئری تمام تراکنش‌های موجودی را بر اساس (ProductId, WarehouseId)
        // گروه‌بندی کرده و موجودی فعلی هر ترکیب را با SUM(SignedQuantity) محاسبه می‌کند.
        // این کار در یک کوئری SQL واحد انجام می‌شود و از N+1 جلوگیری می‌کند.
        // ================================================================
        var stockBalances = await dbContext.StockMovements
            .GroupBy(m => new { m.ProductId, m.WarehouseId })
            .Select(g => new
            {
                g.Key.ProductId,
                g.Key.WarehouseId,
                CurrentStock = g.Sum(m => m.SignedQuantity)
            })
            .ToListAsync(cancellationToken);

        // ================================================================
        // مرحله ۳: ساخت Lookup برای جستجوی سریع موجودی هر ترکیب (Product, Warehouse)
        // ================================================================
        // ⚠️ استفاده از Dictionary با کلید ترکیبی (ProductId, WarehouseId)
        // برای جستجوی O(1) در مرحلهٔ بعد.
        // ================================================================
        var stockLookup = stockBalances.ToDictionary(
            b => (b.ProductId, b.WarehouseId),
            b => b.CurrentStock);

        // ================================================================
        // مرحله ۴: بارگذاری تمام کالاهای فعال (IsActive = true)
        // ================================================================
        // ⚠️ AsNoTracking: چون این یک Query خالص است، نیازی به Tracking نیست.
        // ================================================================
        var activeProducts = await dbContext.Products
            .AsNoTracking()
            .Where(p => p.IsActive)
            .ToListAsync(cancellationToken);

        // ================================================================
        // مرحله ۵: فیلتر کردن انبارهای قابل‌دسترس برای کاربر جاری
        // ================================================================
        // ⚠️ نقطهٔ حیاتی رفع باگ امنیتی این گفتگو:
        // دقیقاً همان منطق فیلتر GetWarehouseListHandler پیاده‌سازی شده است.
        // 
        // اگر کاربر HasAccessToAllWarehouses == true باشد، همهٔ انبارهای فعال را می‌بیند.
        // در غیر این صورت، فقط انبارهایی را می‌بیند که در UserWarehouseAccess ثبت شده‌اند.
        // ================================================================
        IQueryable<Erp.Domain.Entities.Inventory.Warehouse> warehousesQuery =
            dbContext.Warehouses.Where(w => w.IsActive);

        if (!user.HasAccessToAllWarehouses)
        {
            var accessibleWarehouseIds = await dbContext.UserWarehouseAccesses
                .AsNoTracking()
                .Where(a => a.UserId == user.Id)
                .Select(a => a.WarehouseId)
                .ToListAsync(cancellationToken);

            warehousesQuery = warehousesQuery.Where(w => accessibleWarehouseIds.Contains(w.Id));
        }

        var accessibleWarehouses = await warehousesQuery
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        // ================================================================
        // مرحله ۶: ترکیب دکارتی (کالا × انبار) و فیلتر کالاهای کم‌موجود
        // ================================================================
        // ⚠️ برای هر ترکیب (کالای فعال، انبار قابل‌دسترس)، موجودی را از Lookup
        // می‌خوانیم (در صورت عدم وجود، صفر در نظر گرفته می‌شود) و اگر موجودی
        // از MinimumStockLevel کمتر باشد، به لیست گزارش اضافه می‌کنیم.
        // ================================================================
        var lowStockItems = new List<LowStockItemDto>();

        foreach (var product in activeProducts)
        {
            // اگر حداقل موجودی کالا صفر یا کمتر باشد، هیچ‌گاه کم‌موجود نخواهد بود
            // (چون موجودی نمی‌تواند از صفر کمتر شود)
            if (product.MinimumStockLevel <= 0)
                continue;

            foreach (var warehouse in accessibleWarehouses)
            {
                // جستجوی موجودی در Lookup (در صورت عدم وجود، صفر برگردان)
                var currentStock = stockLookup.GetValueOrDefault(
                    (product.Id, warehouse.Id), 0m);

                // اگر موجودی فعلی کمتر از حداقل تعیین‌شده باشد، به لیست اضافه کن
                if (currentStock < product.MinimumStockLevel)
                {
                    lowStockItems.Add(new LowStockItemDto(
                        product.Id,
                        product.Sku,
                        product.Name,
                        warehouse.Id,
                        warehouse.Name,
                        currentStock,
                        product.MinimumStockLevel));
                }
            }
        }

        // ================================================================
        // مرحله ۷: مرتب‌سازی و بازگرداندن نتیجه
        // ================================================================
        // مرتب‌سازی بر اساس نام کالا و سپس نام انبار برای نمایش منظم
        // ================================================================
        var sortedItems = lowStockItems
            .OrderBy(x => x.ProductName)
            .ThenBy(x => x.WarehouseName)
            .ToList();

        return Result<List<LowStockItemDto>>.Success(sortedItems);
    }
}