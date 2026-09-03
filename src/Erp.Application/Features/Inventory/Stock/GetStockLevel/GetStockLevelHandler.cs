using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Inventory.Stock.GetStockLevel;


/// <summary>
/// پردازشگر (Handler) برای <see cref="GetStockLevelQuery"/> که موجودی لحظه‌ای
/// یک کالا را در انبار مشخص محاسبه و بازمی‌گرداند.
/// </summary>
/// <remarks>
/// <para><b>جریان اجرا (Flow):</b></para>
/// <list type="number">
/// <item>بررسی دسترسی خواندن کاربر به انبار هدف (<see cref="IResourceAccessChecker"/>)</item>
/// <item>بارگذاری تمام تراکنش‌های موجودی مربوط به (Product, Warehouse) از دیتابیس</item>
/// <item>محاسبهٔ موجودی خالص با استفاده از <see cref="StockLevelCalculator"/></item>
/// <item>بازگرداندن موجودی به‌عنوان نتیجه</item>
/// </list>
/// <para/>
/// <b>سناریوهای موفق (Success Scenarios):</b>
/// <list type="bullet">
/// <item>نمایش موجودی یک کالا در انبار اصلی برای تأیید موجودی قبل از ثبت سفارش فروش.</item>
/// <item>بررسی موجودی در انبار فروشگاهی برای پاسخ به مشتری دربارهٔ در دسترس بودن کالا.</item>
/// <item>استفاده در داشبورد مدیریتی برای نمایش وضعیت موجودی لحظه‌ای.</item>
/// </list>
/// <para/>
/// <b>سناریوهای خطا (Error Scenarios):</b>
/// <list type="bullet">
/// <item><b>عدم دسترسی به انبار:</b> کاربر مجوز خواندن روی انبار هدف را ندارد.
/// پیام: «شما به این انبار دسترسی ندارید.»</item>
/// <item><b>کالا وجود ندارد:</b> (اختیاری) در صورت نیاز به اعتبارسنجی وجود کالا،
/// می‌توان در Handler بررسی کرد. در پیاده‌سازی فعلی، در صورت عدم وجود کالا،
/// موجودی صفر بازگردانده می‌شود (چون هیچ تراکنشی وجود ندارد).</item>
/// </list>
/// <para/>
/// <b>Edge Cases پوشش‌داده‌شده:</b>
/// <list type="bullet">
/// <item><b>عدم وجود تراکنش:</b> موجودی صفر بازگردانده می‌شود.</item>
/// <item><b>فقط تراکنش‌های ورودی:</b> مجموع تمام ورودی‌ها محاسبه می‌شود.</item>
/// <item><b>فقط تراکنش‌های خروجی:</b> مجموع منفی تمام خروجی‌ها محاسبه می‌شود.</item>
/// <item><b>ترکیب ورودی و خروجی:</b> موجودی خالص (تفاضل) محاسبه می‌شود.</item>
/// <item><b>تراکنش‌های تنظیم دستی (AdjustmentIn/Out):</b> به‌درستی در محاسبه لحاظ می‌شوند.</item>
/// <item><b>تراکنش‌های انتقال (TransferIn/Out):</b> به‌درستی در محاسبه لحاظ می‌شوند.</item>
/// <item><b>Tenant Isolation:</b> Global Query Filter به‌صورت خودکار روی
/// <see cref="StockMovement"/> اعمال می‌شود و فقط تراکنش‌های Tenant جاری را بازمی‌گرداند.</item>
/// </list>
/// <para/>
/// <b>کارایی (Performance):</b>
/// <list type="bullet">
/// <item>فقط دو فیلد <c>MovementType</c> و <c>Quantity</c> از دیتابیس انتخاب می‌شوند
/// (نه کل رکورد)، که پهنای باند و مصرف حافظه را بهینه می‌کند.</item>
/// <item>از <see cref="StockLevelCalculator"/> به‌عنوان یک تابع خالص (Pure Function)
/// استفاده شده است که هیچ وابستگی به DbContext یا I/O ندارد و سریع اجرا می‌شود.</item>
/// <item>کوئری با ایندکس‌های مناسب روی <c>(ProductId, WarehouseId)</c> پشتیبانی می‌شود.</item>
/// </list>
/// </remarks>
public sealed class GetStockLevelHandler(
    IApplicationDbContext dbContext,
    IResourceAccessChecker resourceAccessChecker)
    : IRequestHandler<GetStockLevelQuery, Result<decimal>>
{
    /// <summary>
    /// اجرای منطق دریافت موجودی لحظه‌ای.
    /// </summary>
    /// <param name="request">دستور (Query) حاوی شناسهٔ کالا و انبار</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="Result{T}.Success"/> با موجودی فعلی به‌صورت <see cref="decimal"/>.
    /// در صورت شکست: <see cref="Result{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    public async Task<Result<decimal>> Handle(
        GetStockLevelQuery request,
        CancellationToken cancellationToken)
    {
        // ================================================================
        // مرحله ۱: بررسی دسترسی خواندن کاربر به انبار هدف
        // ================================================================
        // ⚠️ طبق سند ۲، بخش ۷.۵ (دسترسی سطح منبع):
        // حتی Queryهای خواندنی نیز باید دسترسی کاربر را بررسی کنند تا از
        // نشت اطلاعات (Data Leak) بین کاربران و Tenantهای مختلف جلوگیری شود.
        var hasAccess = await resourceAccessChecker.HasAccessAsync(
            ResourceType.Warehouse,
            request.WarehouseId,
            requireWriteAccess: false, // فقط خواندن، نیاز به دسترسی نوشتن نیست
            cancellationToken);

        if (!hasAccess)
            return Result<decimal>.Failure("شما به این انبار دسترسی ندارید.");

        // ================================================================
        // مرحله ۲: بارگذاری تراکنش‌های موجودی مربوط به (Product, Warehouse)
        // ================================================================
        // ⚠️ توجه: Global Query Filter به‌صورت خودکار TenantId را اعمال می‌کند،
        // بنابراین نیازی به فیلتر کردن صریح TenantId نیست.
        // فقط دو فیلد موردنیاز (MovementType و Quantity) انتخاب می‌شوند تا
        // عملکرد (Performance) بهینه شود.
        var movements = await dbContext.StockMovements
            .AsNoTracking()
            .Where(m => m.ProductId == request.ProductId && m.WarehouseId == request.WarehouseId)
            .Select(m => new { m.MovementType, m.Quantity })
            .ToListAsync(cancellationToken);

        // ================================================================
        // مرحله ۳: محاسبهٔ موجودی خالص با استفاده از StockLevelCalculator
        // ================================================================
        // ⚠️ استفاده از StockLevelCalculator به‌جای منطق دستی، مزایای زیر را دارد:
        // - قابل‌تست‌بودن مستقل (Pure Function)
        // - استفادهٔ مجدد در سایر Handlerها (TransferStock, AdjustStock)
        // - تفکیک مسئولیت‌ها (محاسبه از دسترسی به داده جدا شده است)
        // - مقاوم در برابر تغییرات آینده در MovementType
        var balance = StockLevelCalculator.CalculateBalance(
            movements.Select(m => (m.MovementType, m.Quantity)));

        // ================================================================
        // مرحله ۴: بازگرداندن موجودی محاسبه‌شده
        // ================================================================
        return Result<decimal>.Success(balance);
    }
}