using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Inventory.Stock.AdjustStock;

/// <summary>
/// پردازشگر (Handler) برای <see cref="AdjustStockCommand"/> که عملیات
/// تنظیم دستی موجودی (افزایش یا کاهش) را در یک انبار مشخص انجام می‌دهد.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۷.۲ (تنظیم دستی موجودی) و اصلاحات ناشی از بررسی Grok:</b></para>
/// <para><b>سناریوی کامل این Handler:</b></para>
/// <list type="number">
/// <item>بررسی دسترسی نوشتن روی انبار هدف (<see cref="IResourceAccessChecker"/>)</item>
/// <item>بارگذاری اطلاعات کالا از دیتابیس</item>
/// <item>اگر عملیات کاهشی است:
///   <list type="bullet">
///   <item>محاسبهٔ موجودی فعلی با استفاده از <see cref="StockLevelCalculator"/></item>
///   <item>بررسی کفایت موجودی (موجودی ≥ مقدار درخواستی)</item>
///   </list>
/// </item>
/// <item>ایجاد یک <see cref="StockMovement"/> با <see cref="MovementType.AdjustmentIn"/>
/// (برای افزایش) یا <see cref="MovementType.AdjustmentOut"/> (برای کاهش)</item>
/// <item>ثبت رکورد در دیتابیس</item>
/// </list>
/// <para/>
/// <b>نکته‌ی کلیدی معماری (تفکیک Adjustment از In/Out رسمی):</b>
/// این Command همیشه از <see cref="MovementType.AdjustmentIn"/> یا
/// <see cref="MovementType.AdjustmentOut"/> استفاده می‌کند، هرگز از
/// <see cref="MovementType.In"/> یا <see cref="MovementType.Out"/>.
/// دلیل: طبق سند ۴ (بخش ۶ - حسابداری)، <c>Adjustment</c> یک رویداد حسابداری
/// متفاوت از ورود رسمی (از طریق <see cref="ReferenceType.PurchaseOrder"/>)
/// یا خروج رسمی (از طریق <see cref="ReferenceType.SalesOrder"/>) محسوب می‌شود.
/// <c>MovementType.In/Out</c> صرفاً برای ماژول‌های رسمی آینده (خرید/فروش)
/// رزرو شده‌اند تا تفکیک دقیق‌تری در گزارش‌های مالی داشته باشیم.
/// <para/>
/// <b>چرا <see cref="ReferenceType.Manual"/> استفاده می‌شود؟</b>
/// این عملیات یک تنظیم دستی است و به هیچ سند رسمی (خرید، فروش، تولید)
/// ارجاع نمی‌دهد. بنابراین <see cref="ReferenceType.Manual"/> گزینهٔ صحیح است.
/// <para/>
/// <b>چرا <see cref="StorageLocationId"/> اختیاری است؟</b>
/// برخی شرکت‌ها به سطح دقیق‌تری از ردیابی (مکان قفسه‌ای) نیاز دارند و برخی
/// خیر. با اختیاری کردن این فیلد، هر دو گروه پشتیبانی می‌شوند.
/// </remarks>
public sealed class AdjustStockHandler(
    IApplicationDbContext dbContext,
    IResourceAccessChecker resourceAccessChecker)
    : IRequestHandler<AdjustStockCommand, Result>
{
    /// <summary>
    /// اجرای منطق تنظیم دستی موجودی.
    /// </summary>
    /// <param name="request">دستور (Command) حاوی اطلاعات تنظیم موجودی</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="Result.Success"/>.
    /// در صورت شکست: <see cref="Result.Failure"/> با پیام خطای مناسب در موارد زیر:
    /// <list type="bullet">
    /// <item>عدم دسترسی نوشتن روی انبار هدف</item>
    /// <item>عدم وجود کالا در دیتابیس</item>
    /// <item>کمبود موجودی (در عملیات کاهشی)</item>
    /// </list>
    /// </returns>
    /// <remarks>
    /// <para><b>سناریوهای موفق (Success Scenarios):</b></para>
    /// <list type="bullet">
    /// <item>
    /// <b>افزایش دستی موجودی (AdjustmentIn):</b>
    /// انباردار طی انبارگردانی، ۵ عدد کالای اضافی کشف می‌کند که در سیستم ثبت نشده است.
    /// با این Command موجودی را ۵ واحد افزایش می‌دهد.
    /// </item>
    /// <item>
    /// <b>کاهش دستی موجودی (AdjustmentOut):</b>
    /// انباردار متوجه می‌شود ۳ عدد کالا به‌دلیل فساد یا شکستگی از بین رفته است.
    /// با این Command موجودی را ۳ واحد کاهش می‌دهد.
    /// </item>
    /// <item>
    /// <b>اصلاح مغایرت سیستمی:</b>
    /// موجودی سیستم با موجودی فیزیکی مغایرت دارد. انباردار با چندین تنظیم
    /// دستی، موجودی را با واقعیت تطابق می‌دهد.
    /// </item>
    /// </list>
    /// <para/>
    /// <b>سناریوهای خطا (Error Scenarios):</b>
    /// <list type="bullet">
    /// <item>
    /// <b>عدم دسترسی به انبار:</b>
    /// کاربر مجوز نوشتن روی انبار موردنظر را ندارد.
    /// پیام: «شما به این انبار دسترسی ندارید.»
    /// </item>
    /// <item>
    /// <b>کالا وجود ندارد:</b>
    /// شناسهٔ کالا در دیتابیس یافت نشد.
    /// پیام: «کالای مورد نظر یافت نشد.»
    /// </item>
    /// <item>
    /// <b>موجودی ناکافی (کاهش):</b>
    /// موجودی فعلی انبار کمتر از مقدار درخواستی برای کاهش است.
    /// پیام: «موجودی کافی نیست. موجود: X، درخواستی: Y»
    /// </item>
    /// </list>
    /// <para/>
    /// <b>Edge Cases پوشش‌داده‌شده:</b>
    /// <list type="bullet">
    /// <item><b>Quantity = 0:</b> توسط <see cref="StockMovement.Create"/> با
    /// <see cref="ArgumentException"/> رد می‌شود (مقدار باید > ۰ باشد).</item>
    /// <item><b>StockLocationId = null:</b> کاملاً پذیرفته می‌شود (اختیاری).</item>
    /// <item><b>موجودی منفی بعد از کاهش:</b> قبل از عملیات چک می‌شود و از بروز آن جلوگیری می‌گردد.</item>
    /// <item><b>Tenant Isolation:</b> Global Query Filter به‌صورت خودکار اعمال می‌شود.</item>
    /// </list>
    /// <para/>
    /// <b>وابستگی‌ها و امنیت:</b>
    /// <list type="bullet">
    /// <item><see cref="IResourceAccessChecker"/>: تضمین می‌کند کاربر به انبار دسترسی داشته باشد.</item>
    /// <item><see cref="StockLevelCalculator"/>: محاسبهٔ موجودی دقیق و بدون خطا.</item>
    /// <item><see cref="IApplicationDbContext"/>: دسترسی به داده‌ها با رعایت Multi-Tenancy.</item>
    /// </list>
    /// </remarks>
    public async Task<Result> Handle(AdjustStockCommand request, CancellationToken cancellationToken)
    {
        // ================================================================
        // مرحله ۱: بررسی دسترسی نوشتن روی انبار هدف
        // ================================================================
        var hasAccess = await resourceAccessChecker.HasAccessAsync(
            ResourceType.Warehouse,
            request.WarehouseId,
            requireWriteAccess: true,
            cancellationToken);

        if (!hasAccess)
            return Result.Failure("شما به این انبار دسترسی ندارید.");

        // ================================================================
        // مرحله ۲: بارگذاری اطلاعات کالا از دیتابیس
        // ================================================================
        var product = await dbContext.Products
            .FirstOrDefaultAsync(p => p.Id == request.ProductId, cancellationToken);

        if (product is null)
            return Result.Failure("کالای مورد نظر یافت نشد.");

        // ================================================================
        // مرحله ۳: اگر عملیات کاهشی است، کفایت موجودی را بررسی کن
        // ================================================================
        if (!request.IsIncrease)
        {
            var currentStock = await CalculateCurrentStockAsync(
                request.ProductId,
                request.WarehouseId,
                cancellationToken);

            if (currentStock < request.Quantity)
                return Result.Failure($"موجودی کافی نیست. موجود: {currentStock}، درخواستی: {request.Quantity}");
        }

        // ================================================================
        // مرحله ۴: ایجاد رکورد StockMovement با نوع مناسب
        // ================================================================
        // ⚠️ چرا از AdjustmentIn/AdjustmentOut استفاده می‌شود (نه In/Out):
        // طبق سند ۴ (بخش ۶ - حسابداری)، تنظیم دستی یک رویداد مالی متفاوت
        // از ورود/خروج رسمی محسوب می‌شود و باید در گزارش‌های مالی جداگانه
        // نمایش داده شود. این تفکیک برای صورت‌های مالی (ترازنامه و سود و زیان)
        // حیاتی است.
        var movement = StockMovement.Create(
            productId: request.ProductId,
            warehouseId: request.WarehouseId,
            storageLocationId: request.StorageLocationId,
            movementType: request.IsIncrease
                ? MovementType.AdjustmentIn
                : MovementType.AdjustmentOut,
            quantity: request.Quantity,
            unitCost: product.CostPrice, // Snapshot قیمت در لحظهٔ تنظیم
            referenceType: ReferenceType.Manual, // بدون ارجاع به سند رسمی
            referenceId: null,
            relatedMovementId: null,
            note: request.Note);

        // ================================================================
        // مرحله ۵: افزودن به DbContext و ذخیره‌سازی در دیتابیس
        // ================================================================
        dbContext.StockMovements.Add(movement);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    /// <summary>
    /// چرا این متد الان مستقیم SumAsync می‌زند (نه fetch-then-calculate در
    /// حافظه): طبق رفع ریسک این گفتگو، این هم یه بهبود Performance اضافه‌ست
    /// — دیگه نیازی نیست همه رکوردهای (MovementType, Quantity) رو به حافظه
    /// بیاریم و بعد Sum بزنیم؛ خود PostgreSQL این SUM رو مستقیم و بهینه انجام می‌ده.
    /// </summary>
    private async Task<decimal> CalculateCurrentStockAsync(
        Guid productId, Guid warehouseId, CancellationToken cancellationToken)
    {
        return await dbContext.StockMovements
            .Where(m => m.ProductId == productId && m.WarehouseId == warehouseId)
            .SumAsync(m => m.SignedQuantity, cancellationToken);
    }
}