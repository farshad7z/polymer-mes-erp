using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Application.Features.Inventory.Common.Interfaces;
using Erp.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Inventory.Stock.TransferStock;

/// <summary>
/// پردازشگر (Handler) برای <see cref="TransferStockCommand"/> که عملیات
/// انتقال موجودی بین دو انبار (مبدأ و مقصد) را به‌صورت اتمیک (Atomic) انجام می‌دهد.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۷.۵ (انتقال موجودی) و اصلاحات ناشی از بررسی Grok (مشکل #۳):</b></para>
/// <para><b>سناریوی کامل این Handler:</b></para>
/// <list type="number">
/// <item>بررسی دسترسی نوشتن روی انبار مبدأ (<see cref="IResourceAccessChecker"/>)</item>
/// <item>بررسی دسترسی نوشتن روی انبار مقصد</item>
/// <item>بارگذاری اطلاعات کالا از دیتابیس</item>
/// <item>محاسبهٔ موجودی فعلی انبار مبدأ با استفاده از <see cref="StockLevelCalculator"/></item>
/// <item>بررسی کفایت موجودی در مبدأ (موجودی ≥ مقدار درخواستی)</item>
/// <item>ایجاد رکورد <see cref="StockMovement"/> با <see cref="MovementType.TransferOut"/></item>
/// <item>ایجاد رکورد <see cref="StockMovement"/> با <see cref="MovementType.TransferIn"/> و
/// اتصال آن به TransferOut از طریق <c>relatedMovementId</c></item>
/// <item>ذخیرهٔ هر دو رکورد در یک فراخوانی <see cref="SaveChangesAsync"/> واحد (اتمیک)</item>
/// </list>
/// <para/>
/// <b>نکتهٔ کلیدی معماری (رفع مشکل #۳ Grok - حذف SaveChanges میانی):</b>
/// در نسخه‌های قبلی، برای دریافت <c>Id</c> تراکنش خروج (TransferOut) و ارسال آن به
/// تراکنش ورود (TransferIn)، یک <see cref="SaveChangesAsync"/> میانی انجام می‌شد.
/// این کار هم شکننده بود (احتمال بروز خطا بین دو SaveChanges) و هم کارایی را کاهش می‌داد.
/// <para/>
/// طبق طراحی <see cref="AuditableEntity"/> (سند ۲، بخش ۵)، فیلد <c>Id</c> با استفاده از
/// <c>Guid.NewGuid()</c> در Property Initializer مقداردهی می‌شود. این یعنی بلافاصله
/// پس از فراخوانی <see cref="StockMovement.Create"/>، شناسه (Id) در حافظه (In-Memory)
/// در دسترس است و نیازی به ذخیره‌سازی در دیتابیس برای تولید آن وجود ندارد (برخلاف
/// کلیدهای Auto-Increment که فقط پس از INSERT واقعی مقدار می‌گیرند).
/// <para/>
/// بنابراین می‌توان <c>transferOut.Id</c> را مستقیماً به <c>transferIn</c> به‌عنوان
/// <c>relatedMovementId</c> نسبت داد و هر دو رکورد را در یک <see cref="SaveChangesAsync"/>
/// واحد ذخیره کرد که هم ساده‌تر، هم کارآمدتر و هم امن‌تر است.
/// <para/>
/// <b>چرا هر دو رکورد در یک تراکنش واحد ذخیره می‌شوند؟</b>
/// <list type="bullet">
/// <item><b>اتمی بودن (Atomicity):</b> هر دو رکورد وابسته به هم هستند و باید
/// با هم موفق یا با هم شکست بخورند. در غیر این صورت، ممکن است کالا از انبار
/// مبدأ خارج شود ولی به مقصد نرسد (یا برعکس).</item>
/// <item><b>کارایی (Performance):</b> یک Round-trip به دیتابیس، کارایی بالاتری
/// نسبت به دو Round-trip جداگانه دارد.</item>
/// <item><b>سادگی (Simplicity):</b> کد خواناتر و قابل‌نگهداری‌تر است.</item>
/// </list>
/// <para/>
/// <b>سناریوهای موفق:</b>
/// <list type="bullet">
/// <item>انتقال ۱۰۰ عدد کالا از انبار مرکزی به انبار فروشگاهی برای تأمین سفارش مشتری.</item>
/// <item>انتقال ۵۰ کیلوگرم مواد اولیه از انبار اصلی به خط تولید.</item>
/// <item>انتقال کالاهای معیوب به انبار ضایعات برای بررسی کیفیت.</item>
/// </list>
/// <para/>
/// <b>سناریوهای خطا:</b>
/// <list type="bullet">
/// <item><b>عدم دسترسی به مبدأ:</b> کاربر مجوز نوشتن روی انبار مبدأ را ندارد.</item>
/// <item><b>عدم دسترسی به مقصد:</b> کاربر مجوز نوشتن روی انبار مقصد را ندارد.</item>
/// <item><b>کالا وجود ندارد:</b> شناسهٔ کالا در دیتابیس یافت نشد.</item>
/// <item><b>موجودی ناکافی:</b> موجودی انبار مبدأ کمتر از مقدار درخواستی است.</item>
/// <item><b>Race Condition:</b> با <see cref="ITransactionalRequest"/> و سطح
/// <see cref="IsolationLevel.Serializable"/> مدیریت می‌شود.</item>
/// </list>
/// </remarks>
public sealed class TransferStockHandler(
    IApplicationDbContext dbContext,
    IResourceAccessChecker resourceAccessChecker,
     IStockLevelQueryService stockLevelQueryService)
    : IRequestHandler<TransferStockCommand, Result>
{
    /// <summary>
    /// اجرای منطق انتقال موجودی بین دو انبار.
    /// </summary>
    /// <param name="request">دستور (Command) حاوی اطلاعات انتقال موجودی</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="Result.Success"/>.
    /// در صورت شکست: <see cref="Result.Failure"/> با پیام خطای مناسب.
    /// </returns>
    public async Task<Result> Handle(TransferStockCommand request, CancellationToken cancellationToken)
    {
        // ================================================================
        // مرحله ۱: بررسی دسترسی نوشتن روی انبار مبدأ
        // ================================================================
        // ⚠️ طبق سند ۲، بخش ۷ (مدیریت دسترسی سطح منبع)، کاربر باید به
        // هر دو انبار دسترسی نوشتن داشته باشد تا انتقال انجام شود.
        // ================================================================
        var hasSourceAccess = await resourceAccessChecker.HasAccessAsync(
            ResourceType.Warehouse,
            request.SourceWarehouseId,
            requireWriteAccess: true,
            cancellationToken);

        if (!hasSourceAccess)
            return Result.Failure("شما به انبار مبدا دسترسی ندارید.");

        // ================================================================
        // مرحله ۲: بررسی دسترسی نوشتن روی انبار مقصد
        // ================================================================
        var hasDestinationAccess = await resourceAccessChecker.HasAccessAsync(
            ResourceType.Warehouse,
            request.DestinationWarehouseId,
            requireWriteAccess: true,
            cancellationToken);

        if (!hasDestinationAccess)
            return Result.Failure("شما به انبار مقصد دسترسی ندارید.");

        // ================================================================
        // مرحله ۳: بارگذاری اطلاعات کالا از دیتابیس
        // ================================================================
        var product = await dbContext.Products
            .FirstOrDefaultAsync(p => p.Id == request.ProductId, cancellationToken);

        if (product is null)
            return Result.Failure("کالای مورد نظر یافت نشد.");

        // ================================================================
        // مرحله ۴: محاسبهٔ موجودی فعلی انبار مبدأ
        // ================================================================
        var sourceStock = await CalculateCurrentStockAsync(
            request.ProductId,
            request.SourceWarehouseId,
            cancellationToken);

        // ================================================================
        // مرحله ۵: بررسی کفایت موجودی در مبدأ
        // ================================================================
        if (sourceStock < request.Quantity)
            return Result.Failure($"موجودی انبار مبدا کافی نیست. موجود: {sourceStock}، درخواستی: {request.Quantity}");

        // ================================================================
        // مرحله ۶: ایجاد رکورد خروج از مبدأ (TransferOut)
        // ================================================================
        // ⚠️ توجه: transferOut.Id در حافظه (In-Memory) با Guid.NewGuid() مقداردهی می‌شود
        // و بدون نیاز به SaveChanges میانی در دسترس است.
        // 
        // ReferenceType.Transfer نشان‌دهندهٔ منشأ انتقال است.
        // ================================================================
        var transferOut = StockMovement.Create(
            productId: request.ProductId,
            warehouseId: request.SourceWarehouseId,
            storageLocationId: null, // در این نسخه پشتیبانی نمی‌شود
            movementType: MovementType.TransferOut,
            quantity: request.Quantity,
            unitCost: product.CostPrice, // Snapshot قیمت در لحظهٔ انتقال
            referenceType: ReferenceType.Transfer,
            referenceId: null, // در صورت وجود سند انتقال، اینجا مقداردهی می‌شود
            relatedMovementId: null, // TransferOut هیچ ارتباطی به تراکنش قبلی ندارد
            note: request.Note);

        // ================================================================
        // مرحله ۷: ایجاد رکورد ورود به مقصد (TransferIn) با اتصال به TransferOut
        // ================================================================
        // ⚠️ transferOut.Id مستقیماً به‌عنوان relatedMovementId استفاده می‌شود
        // بدون نیاز به SaveChanges میانی (طبق توضیحات معماری بالا).
        // 
        // این اتصال، امکان ردیابی زنجیره‌ای انتقال را فراهم می‌کند.
        // ================================================================
        var transferIn = StockMovement.Create(
            productId: request.ProductId,
            warehouseId: request.DestinationWarehouseId,
            storageLocationId: null,
            movementType: MovementType.TransferIn,
            quantity: request.Quantity,
            unitCost: product.CostPrice, // همان Snapshot قیمت (بدون تغییر)
            referenceType: ReferenceType.Transfer,
            referenceId: null,
            relatedMovementId: transferOut.Id, // ← اتصال به خروج (با استفاده از Id در حافظه)
            note: request.Note);

        // ================================================================
        // مرحله ۸: افزودن هر دو رکورد به DbContext
        // ================================================================
        dbContext.StockMovements.Add(transferOut);
        dbContext.StockMovements.Add(transferIn);

        // ================================================================
        // مرحله ۹: ذخیرهٔ هر دو رکورد در یک تراکنش واحد (اتمیک)
        // ================================================================
        // ⚠️ چرا یک SaveChangesAsync واحد (نه دو تای جداگانه):
        // - هر دو رکورد وابسته به هم هستند و باید با هم موفق یا با هم شکست بخورند.
        // - یک Round-trip به دیتابیس، کارایی بالاتری نسبت به دو Round-trip جداگانه دارد.
        // - از بروز وضعیت ناسازگار (Inconsistent State) جلوگیری می‌کند.
        // - این اصلاح مستقیماً مشکل #۳ شناسایی‌شده توسط Grok را برطرف می‌کند.
        // ================================================================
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