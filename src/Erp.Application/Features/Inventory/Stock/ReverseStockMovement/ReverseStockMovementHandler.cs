using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Inventory.Stock.ReverseStockMovement;

/// <summary>
/// پردازشگر (Handler) برای <see cref="ReverseStockMovementCommand"/> — عملیات
/// اصلاح (Reversal) یک تراکنش موجودی قبلی بر اساس اصل Immutable Ledger.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۷.۳ (اصلاح تراکنش‌ها) و سند ۳، بخش ۳ (Immutable Ledger):</b></para>
/// <para><b>سناریوی کامل این Handler (نسخه‌ی نهایی اصلاح‌شده طبق دو یافته‌ی این گفتگو):</b></para>
/// <list type="number">
/// <item>بارگذاری تراکنش اصلی (Original) با شناسهٔ داده‌شده از دیتابیس.</item>
/// <item>بررسی دسترسی نوشتن کاربر روی انبار همان تراکنش (با <see cref="IResourceAccessChecker"/>).</item>
/// <item><b>اصلاح #۲ این گفتگو:</b> جلوگیری از برگشت یک رکورد Reversal در سطح Handler
/// (نه فقط UI) تا از زنجیره‌ی نامحدود Reversal-of-Reversal جلوگیری شود.</item>
/// <item>بررسی اینکه این تراکنش از نوع <see cref="MovementType.TransferIn"/>
/// یا <see cref="MovementType.TransferOut"/> نباشد (تصمیم معماری این گفتگو).</item>
/// <item>جلوگیری از Reversal دوگانه (هر تراکنش فقط یک‌بار قابل برگشت است).</item>
/// <item>تعیین نوع حرکت معکوس (In ↔ Out, AdjustmentIn ↔ AdjustmentOut).</item>
/// <item>بررسی کفایت موجودی در صورت کاهشی بودن برگشت (Out یا AdjustmentOut).</item>
/// <item><b>اصلاح #۱ این گفتگو:</b> استفاده از <see cref="StockMovement.UnitCost"/>
/// تراکنش اصلی (Snapshot قیمت لحظهٔ ثبت) به‌جای قیمت فعلی کالا، برای حفظ
/// یکپارچگی گزارش بهای تمام‌شده.</item>
/// <item>ثبت یک <see cref="StockMovement"/> جدید با جهت مخالف و <see cref="ReferenceType.Reversal"/>.</item>
/// <item>ذخیره‌سازی در دیتابیس.</item>
/// </list>
/// <para/>
/// <b>قوانین Business کلیدی (مطابق با سند ۳، بخش ۷.۳):</b>
/// <list type="bullet">
/// <item><b>Immutable Ledger:</b> تراکنش اصلی هرگز ویرایش یا حذف نمی‌شود؛
/// اصلاح فقط با ثبت یک تراکنش جدید با جهت مخالف انجام می‌شود.</item>
/// <item><b>جلوگیری از Reversal دوگانه:</b> هر تراکنش فقط یک‌بار قابل برگشت است.</item>
/// <item><b>عدم پشتیبانی از برگشت Transfer:</b> تراکنش‌های انتقال بین انبار
/// به‌دلیل ماهیت دوطرفه، نیاز به <see cref="ReverseTransferCommand"/> دارند.</item>
/// <item><b>بررسی کفایت موجودی:</b> قبل از برگشت کاهشی، موجودی انبار بررسی می‌شود.</item>
/// <item><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Stock_Reverse</c> — فقط Admin.</item>
/// <item><b>عدم برگشت یک Reversal:</b> یک تراکنش اصلاحی (Reversal) خودش قابل اصلاح مجدد نیست
/// (جلوگیری از زنجیره‌ی نامحدود Reversal-of-Reversal).</item>
/// </list>
/// <para/>
/// <b>اصلاح #۱ — استفاده از UnitCost تراکنش اصلی (نه قیمت فعلی کالا):</b>
/// <list type="bullet">
/// <item><b>مشکل نسخهٔ قبلی:</b> به‌اشتباه از <c>product.CostPrice</c> (قیمت امروز کالا)
/// برای سند اصلاحی استفاده می‌کرد، در حالی که خود Entity <see cref="StockMovement"/>
/// صریح می‌گوید <c>UnitCost</c> باید «مستقل از تغییر بعدی Product.CostPrice» باشد.</item>
/// <item><b>ریسک:</b> اگر قیمت کالا بین ثبت تراکنش اصلی و Reverse کردنش تغییر کرده باشد،
/// نسخهٔ اشتباه باعث می‌شد سند اصلاحی با قیمت غلط ثبت شود — مستقیماً
/// روی صحت گزارش بهای تمام‌شده اثر می‌گذاشت.</item>
/// <item><b>راه‌حل:</b> استفاده از <c>originalMovement.UnitCost</c> (Snapshot قیمت
/// لحظهٔ ثبت اصلی) به‌جای <c>product.CostPrice</c> (قیمت امروز).</item>
/// </list>
/// <para/>
/// <b>اصلاح #۲ — جلوگیری از Reverse کردن یک رکورد Reversal، در سطح Handler (نه فقط UI):</b>
/// <list type="bullet">
/// <item><b>مشکل نسخهٔ قبلی:</b> این محدودیت را فقط با مخفی‌کردن دکمه در
/// <c>StockHistoryDialog.razor</c> اعمال می‌کرد — که یعنی یک تماس مستقیم به
/// Endpoint (بدون عبور از UI) می‌توانست این محدودیت را کاملاً دور بزند.</item>
/// <item><b>ریسک:</b> یک زنجیره‌ی نامحدود Reversal-of-Reversal ممکن می‌شد که
/// کل مفهوم «بازگشت به وضعیت اصلی» را بی‌معنا می‌کرد.</item>
/// <item><b>راه‌حل:</b> طبق اصل تکراری این پروژه («UI فقط برای UX، API منبع اصلی
/// enforce کردن قوانین است»)، این چک حالا مستقیم در Handler انجام می‌شود.</item>
/// </list>
/// <para/>
/// <b>Edge Cases پوشش‌داده‌شده:</b>
/// <list type="bullet">
/// <item><b>تراکنش اصلی وجود ندارد:</b> پیام «تراکنش موجودی مورد نظر یافت نشد.»</item>
/// <item><b>عدم دسترسی به انبار:</b> پیام «شما به انبار این تراکنش دسترسی ندارید.»</item>
/// <item><b>تلاش برای برگشت یک Reversal:</b> پیام «یک تراکنش اصلاحی (Reversal) خودش قابل اصلاح مجدد نیست.»</item>
/// <item><b>تراکنش از نوع Transfer:</b> پیام «اصلاح مستقیم تراکنش‌های انتقال بین انبار در این نسخه پشتیبانی نمی‌شود...»</item>
/// <item><b>تراکنش قبلاً برگشت خورده است:</b> پیام «این تراکنش قبلاً اصلاح (Reverse) شده است.»</item>
/// <item><b>موجودی ناکافی برای برگشت کاهشی:</b> پیام «موجودی کافی برای اصلاح این تراکنش وجود ندارد...»</item>
/// <item><b>نوع تراکنش پشتیبانی‌نشده:</b> <see cref="InvalidOperationException"/> در نگاشت MovementType.</item>
/// </list>
/// <para/>
/// <b>تفاوت با <see cref="AdjustStockCommand"/>:</b>
/// <list type="bullet">
/// <item><see cref="AdjustStockCommand"/>: یک تنظیم دستی مستقل (بدون ارجاع به تراکنش دیگر).</item>
/// <item><see cref="ReverseStockMovementHandler"/>: یک برگشت دقیق که به یک تراکنش خاص
/// ارجاع می‌دهد و تاریخچهٔ اصلاح را ثبت می‌کند (<c>ReferenceType.Reversal</c>).</item>
/// </list>
/// </remarks>
public sealed class ReverseStockMovementHandler(
    IApplicationDbContext dbContext,
    IResourceAccessChecker resourceAccessChecker)
    : IRequestHandler<ReverseStockMovementCommand, Result>
{
    /// <summary>
    /// اجرای منطق اصلاح (Reversal) یک تراکنش موجودی قبلی.
    /// </summary>
    /// <param name="request">دستور (Command) حاوی شناسهٔ تراکنش اصلی و دلیل اختیاری.</param>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="Result.Success"/>.
    /// در صورت شکست: <see cref="Result.Failure"/> با پیام خطای مناسب.
    /// </returns>
    public async Task<Result> Handle(ReverseStockMovementCommand request, CancellationToken cancellationToken)
    {
        // ================================================================
        // مرحله ۱: بارگذاری تراکنش اصلی (Original Movement)
        // ================================================================
        // ⚠️ توجه: Global Query Filter به‌صورت خودکار TenantId را اعمال می‌کند،
        // بنابراین فقط تراکنش‌های شرکت جاری قابل‌دسترس هستند.
        // ================================================================
        var originalMovement = await dbContext.StockMovements
            .FirstOrDefaultAsync(m => m.Id == request.OriginalMovementId, cancellationToken);

        if (originalMovement is null)
            return Result.Failure("تراکنش موجودی مورد نظر یافت نشد.");

        // ================================================================
        // مرحله ۲: بررسی دسترسی نوشتن به انبار تراکنش اصلی
        // ================================================================
        // ⚠️ طبق سند ۲، بخش ۷ (مدیریت دسترسی سطح منبع)، کاربر باید به
        // انباری که تراکنش در آن ثبت شده، دسترسی نوشتن داشته باشد.
        // ================================================================
        var hasAccess = await resourceAccessChecker.HasAccessAsync(
            ResourceType.Warehouse,
            originalMovement.WarehouseId,
            requireWriteAccess: true,
            cancellationToken);

        if (!hasAccess)
            return Result.Failure("شما به انبار این تراکنش دسترسی ندارید.");

        // ================================================================
        // مرحله ۳: اصلاح #۲ این گفتگو — جلوگیری از Reverse کردن یک Reversal
        // ================================================================
        // ⚠️ چرا این چک در Handler لازم است (نه فقط UI)؟
        // یک رکورد Reversal خودش نباید دوباره Reverse شود (وگرنه یک
        // زنجیره‌ی نامحدود Reversal-of-Reversal ممکن می‌شد که کل مفهوم
        // «بازگشت به وضعیت اصلی» را بی‌معنا می‌کرد).
        // 
        // نسخهٔ قبلی این محدودیت را فقط با مخفی‌کردن دکمه در UI اعمال می‌کرد
        // — که یعنی یک تماس مستقیم به Endpoint (بدون عبور از UI) می‌توانست
        // این محدودیت را کاملاً دور بزند.
        // 
        // طبق اصل تکراری این پروژه («UI فقط برای UX، API منبع اصلی
        // enforce کردن قوانین است»)، این چک حالا مستقیم در Handler انجام می‌شود.
        // ================================================================
        if (originalMovement.ReferenceType == ReferenceType.Reversal)
        {
            return Result.Failure("یک تراکنش اصلاحی (Reversal) خودش قابل اصلاح مجدد نیست.");
        }

        // ================================================================
        // مرحله ۴: بررسی عدم پشتیبانی از برگشت تراکنش‌های Transfer
        // ================================================================
        // ⚠️ چرا این چک لازم است (طبق تصمیم صریح این گفتگو، نه حدس)؟
        // نوع Transfer دوطرفه است (RelatedMovementId به سمت دیگرش وصل است).
        // Reversal یک‌طرفه باعث ناسازگاری واقعی موجودی بین دو انبار
        // می‌شود (کالا «تکثیر» یا «گم» می‌شود). این محدودیت شناخته‌شده و
        // آگاهانه است، نه یک Gap فراموش‌شده.
        // 
        // راه‌حل جایگزین برای اصلاح Transfer اشتباه:
        // از <see cref="ReverseTransferCommand"/> یا تنظیم دستی موجودی (Adjust)
        // روی هر دو انبار استفاده کنید.
        // ================================================================
        if (originalMovement.MovementType is MovementType.TransferIn or MovementType.TransferOut)
        {
            return Result.Failure(
                "اصلاح مستقیم تراکنش‌های انتقال بین انبار در این نسخه پشتیبانی نمی‌شود. " +
                "برای اصلاح یک انتقال اشتباه، از ReverseTransferCommand یا تنظیم دستی موجودی (Adjust) روی هر دو انبار استفاده کنید.");
        }

        // ================================================================
        // مرحله ۵: جلوگیری از Reversal دوگانه (Double Reversal)
        // ================================================================
        // ⚠️ چرا این چک لازم است؟
        // بدون آن، یک کاربر می‌توانست چند بار روی یک تراکنش Reverse بزند
        // و موجودی را به‌طور نامحدود دستکاری کند.
        // 
        // یک تراکنش Reversal با دو شرط شناسایی می‌شود:
        // 1. RelatedMovementId == شناسهٔ تراکنش اصلی
        // 2. ReferenceType == ReferenceType.Reversal
        // ================================================================
        var alreadyReversed = await dbContext.StockMovements
            .AnyAsync(
                m => m.RelatedMovementId == originalMovement.Id
                     && m.ReferenceType == ReferenceType.Reversal,
                cancellationToken);

        if (alreadyReversed)
            return Result.Failure("این تراکنش قبلاً اصلاح (Reverse) شده است.");

        // ================================================================
        // مرحله ۶: تعیین نوع حرکت معکوس (Reversed MovementType)
        // ================================================================
        // ⚠️ چرا این نگاشت دستی (نه یک متد عمومی روی MovementType)؟
        // این منطق فقط در همین یک‌جا لازم است — طبق اصل «از Overengineering
        // دوری کن» (YAGNI)، یک Extension Method برای فقط یک نقطهٔ استفاده
        // Justify نمی‌شود.
        // 
        // نگاشت:
        // In          → Out
        // Out         → In
        // AdjustmentIn → AdjustmentOut
        // AdjustmentOut → AdjustmentIn
        // ================================================================
        var reversedMovementType = originalMovement.MovementType switch
        {
            MovementType.In => MovementType.Out,
            MovementType.Out => MovementType.In,
            MovementType.AdjustmentIn => MovementType.AdjustmentOut,
            MovementType.AdjustmentOut => MovementType.AdjustmentIn,
            _ => throw new InvalidOperationException("نوع تراکنش برای اصلاح پشتیبانی نمی‌شود.")
        };

        // ================================================================
        // مرحله ۷: بررسی کفایت موجودی (در صورت کاهشی بودن Reversal)
        // ================================================================
        // ⚠️ چرا فقط وقتی جهت اصلاح «کاهشی» است این چک انجام می‌شود؟
        // اگر جهت اصلاح «افزایشی» باشد (مثلاً Reverse کردن یک Out که تبدیل به In می‌شود)،
        // هیچ ریسک موجودی منفی وجود ندارد — موجودی فقط افزایش می‌یابد.
        // 
        // اما اگر جهت اصلاح «کاهشی» باشد (مثلاً Reverse کردن یک In که تبدیل به Out می‌شود)،
        // باید اطمینان حاصل کنیم که موجودی فعلی کافی است.
        // ================================================================
        var isReductive = reversedMovementType is MovementType.Out or MovementType.AdjustmentOut;

        if (isReductive)
        {
            var currentStock = await CalculateCurrentStockAsync(
                originalMovement.ProductId,
                originalMovement.WarehouseId,
                cancellationToken);

            if (currentStock < originalMovement.Quantity)
                return Result.Failure(
                    $"موجودی کافی برای اصلاح این تراکنش وجود ندارد. موجود: {currentStock}، مقدار لازم: {originalMovement.Quantity}");
        }

        // ================================================================
        // مرحله ۸: ایجاد تراکنش Reversal جدید با اصلاح #۱
        // ================================================================
        // ⚠️ اصلاح #۱ این گفتگو — استفاده از UnitCost تراکنش اصلی:
        // نسخهٔ قبلی به‌اشتباه `product.CostPrice` (قیمت امروز کالا) را برای
        // سند اصلاحی استفاده می‌کرد، در حالی که خود Entity StockMovement صریح
        // می‌گوید UnitCost باید «مستقل از تغییر بعدی Product.CostPrice» باشد.
        // 
        // اگر قیمت کالا بین ثبت تراکنش اصلی و Reverse کردنش تغییر کرده باشد،
        // نسخهٔ اشتباه باعث می‌شد سند اصلاحی با قیمت غلط ثبت شود — مستقیماً
        // روی صحت گزارش بهای تمام‌شده اثر می‌گذاشت.
        // 
        // راه‌حل: استفاده از originalMovement.UnitCost (Snapshot قیمت
        // لحظهٔ ثبت اصلی) به‌جای product.CostPrice (قیمت امروز).
        // ================================================================
        var reversalMovement = StockMovement.Create(
            productId: originalMovement.ProductId,
            warehouseId: originalMovement.WarehouseId,
            storageLocationId: originalMovement.StorageLocationId, // حفظ مکان اصلی (اختیاری)
            movementType: reversedMovementType,
            quantity: originalMovement.Quantity,
            unitCost: originalMovement.UnitCost, // ← اصلاح #۱: Snapshot قیمت لحظهٔ ثبت اصلی
            referenceType: ReferenceType.Reversal,
            referenceId: originalMovement.Id, // ارجاع به تراکنش اصلی
            relatedMovementId: originalMovement.Id, // اتصال به تراکنش اصلی
            note: request.Reason ?? $"اصلاح خودکار تراکنش {originalMovement.Id}");

        // ================================================================
        // مرحله ۹: ذخیره‌سازی تراکنش جدید در دیتابیس
        // ================================================================
        dbContext.StockMovements.Add(reversalMovement);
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