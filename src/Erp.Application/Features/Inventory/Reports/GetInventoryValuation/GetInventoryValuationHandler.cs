using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Inventory.Reports.GetInventoryValuation;

/// <summary>
/// پردازشگر (Handler) برای <see cref="GetInventoryValuationQuery"/> — دریافت
/// گزارش ارزش ریالی/ارزی کل موجودی یک انبار مشخص.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۶ (گزارش‌های انبار - Inventory Valuation Report):</b></para>
/// <para><b>سناریوی Business:</b></para>
/// مدیر مالی یا انبار نیاز به مشاهدهٔ ارزش کل موجودی یک انبار بر اساس قیمت تمام‌شده
/// (Cost Price) هر کالا دارد. این گزارش در صورت‌های مالی (ترازنامه) و برای محاسبهٔ
/// ارزش دارایی‌های جاری شرکت حیاتی است.
/// <para/>
/// <b>نکتهٔ کلیدی محاسبه (Weighted Average واقعی، نه میانگین ساده):</b>
/// ارزش هر خط (LineValue) به‌جای «UnitCost × مجموع Quantity» با
/// «SUM(SignedQuantity × UnitCost)» محاسبه می‌شود — طبق طراحی <see cref="StockMovement.UnitCost"/>
/// (Snapshot قیمت لحظه ثبت هر تراکنش)، هر رکورد StockMovement ممکن است قیمت متفاوتی
/// داشته باشد (نوسان قیمت خرید در طول زمان)؛ این فرمول، دقیقاً ارزش واقعی و وزن‌دار
/// هر بخش از موجودی را محاسبه می‌کند، نه یک میانگین ساده که دقت را از بین می‌برد.
/// <para/>
/// <b>دسترسی و امنیت (طبق سند ۲، بخش ۷.۵):</b>
/// کاربر باید به انبار موردنظر دسترسی خواندن داشته باشد (بررسی با <see cref="IResourceAccessChecker"/>).
/// </remarks>
public sealed class GetInventoryValuationHandler(
    IApplicationDbContext dbContext,
    IResourceAccessChecker resourceAccessChecker)
    : IRequestHandler<GetInventoryValuationQuery, Result<InventoryValuationDto>>
{
    /// <summary>
    /// اجرای منطق دریافت گزارش ارزش موجودی انبار.
    /// </summary>
    /// <param name="request">درخواست (Query) حاوی شناسهٔ انبار</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="Result{T}.Success"/> با <see cref="InventoryValuationDto"/>.
    /// در صورت شکست: <see cref="Result{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    public async Task<Result<InventoryValuationDto>> Handle(
        GetInventoryValuationQuery request,
        CancellationToken cancellationToken)
    {
        // ================================================================
        // مرحله ۱: بررسی دسترسی خواندن کاربر به انبار هدف
        // ================================================================
        // ⚠️ طبق سند ۲، بخش ۷.۵، حتی Queryهای خواندنی نیز باید دسترسی کاربر
        // را بررسی کنند تا از نشت اطلاعات (Data Leak) جلوگیری شود.
        // ================================================================
        var hasAccess = await resourceAccessChecker.HasAccessAsync(
            ResourceType.Warehouse,
            request.WarehouseId,
            requireWriteAccess: false,
            cancellationToken);

        if (!hasAccess)
            return Result<InventoryValuationDto>.Failure("شما به این انبار دسترسی ندارید.");

        // ================================================================
        // مرحله ۲: بارگذاری اطلاعات انبار (برای نمایش نام در گزارش)
        // ================================================================
        var warehouse = await dbContext.Warehouses
            .AsNoTracking()
            .FirstOrDefaultAsync(w => w.Id == request.WarehouseId, cancellationToken);

        if (warehouse is null)
            return Result<InventoryValuationDto>.Failure("انبار مورد نظر یافت نشد.");

        // ================================================================
        // مرحله ۳: بارگذاری تمام تراکنش‌های موجودی انبار با اطلاعات قیمت
        // ================================================================
        // ⚠️ چرا `m.UnitCost.Amount` مستقیماً قابل استفاده است (نه EF.Property)؟
        // طبق نگاشت OwnsOne در StockMovementConfiguration، UnitCost یک Value Object
        // است که به‌صورت دو ستون جدا (UnitCostAmount, UnitCostCurrencyCode) ذخیره می‌شود.
        // EF Core 6+ به‌خوبی دسترسی به Propertyهای تو در توی Owned Type را در
        // عبارات Select ترجمه می‌کند، بنابراین نیازی به EF.Property صریح نیست.
        // 
        // در صورت بروز خطای ترجمه در نسخه‌های قدیمی‌تر، می‌توان از EF.Property استفاده کرد:
        // UnitCostAmount = EF.Property<decimal>(m, "UnitCostAmount")
        // ================================================================
        var movements = await dbContext.StockMovements
            .Where(m => m.WarehouseId == request.WarehouseId)
            .Select(m => new
            {
                m.ProductId,
                m.SignedQuantity,
                UnitCostAmount = m.UnitCost.Amount,
                CurrencyCode = m.UnitCost.CurrencyCode
            })
            .ToListAsync(cancellationToken);

        // ================================================================
        // مرحله ۴: بارگذاری اطلاعات کالاها برای تبدیل شناسه به نام و SKU
        // ================================================================
        var products = await dbContext.Products
            .AsNoTracking()
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        // ================================================================
        // مرحله ۵: تعیین ارز گزارش (از اولین تراکنش)
        // ================================================================
        // ⚠️ چرا CurrencyCode از اولین تراکنش گرفته می‌شود (نه چک هر تراکنش جدا)؟
        // طبق فرض ساده‌سازی این نسخه — سیستم فعلاً چندارزی‌بودن هم‌زمان یک کالا را
        // در نظر نمی‌گیرد (طبق محدودیت شناخته‌شده Money که در سند ۲ هم ثبت شده).
        // این محدودیت در Architecture-Deviations-Log ثبت می‌شود.
        // ================================================================
        var currencyCode = movements.FirstOrDefault()?.CurrencyCode ?? "IRR";

        // ================================================================
        // مرحله ۶: محاسبهٔ موجودی و ارزش هر کالا با GroupBy
        // ================================================================
        // ⚠️ ارزش واقعی هر کالا = SUM(SignedQuantity × UnitCostAmount)
        // 
        // چرا این فرمول به‌جای «موجودی کل × میانگین قیمت» استفاده می‌شود؟
        // زیرا هر تراکنش ممکن است قیمت متفاوتی داشته باشد (نوسان قیمت خرید).
        // این روش (که در حسابداری به FIFO یا Weighted Average معروف است)
        // دقیق‌ترین ارزش را برای موجودی لحظه‌ای ارائه می‌دهد.
        // ================================================================
        var lines = movements
            .GroupBy(m => m.ProductId)
            .Where(g => products.ContainsKey(g.Key)) // فقط کالاهای موجود
            .Select(g =>
            {
                var product = products[g.Key];
                var quantity = g.Sum(m => m.SignedQuantity);
                var lineValue = g.Sum(m => m.SignedQuantity * m.UnitCostAmount);

                return new InventoryValuationLineDto(
                    g.Key,
                    product.Sku,
                    product.Name,
                    quantity,
                    lineValue);
            })
            // ⚠️ چرا فیلتر Quantity > 0 ضروری است؟
            // کالاهایی که موجودی صفر یا منفی دارند در گزارش ارزش بی‌معنا هستند
            // و نباید در لیست نمایش داده شوند.
            .Where(line => line.Quantity > 0)
            .OrderByDescending(line => line.LineValue) // مرتب‌سازی بر اساس بیشترین ارزش
            .ToList();

        // ================================================================
        // مرحله ۷: محاسبهٔ ارزش کل (جمع تمام خطوط)
        // ================================================================
        var totalValue = lines.Sum(l => l.LineValue);

        // ================================================================
        // مرحله ۸: بازگرداندن گزارش کامل
        // ================================================================
        return Result<InventoryValuationDto>.Success(
            new InventoryValuationDto(
                warehouse.Id,
                warehouse.Name,
                totalValue,
                currencyCode,
                lines));
    }
}