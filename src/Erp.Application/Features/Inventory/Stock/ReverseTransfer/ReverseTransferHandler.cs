using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Application.Features.Inventory.Common.Interfaces;
using Erp.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Inventory.Stock.ReverseTransfer;

/// <summary>
/// پردازشگر (Handler) برای <see cref="ReverseTransferCommand"/> — اصلاح کامل
/// یک انتقال موجودی بین دو انبار (Reversal of a Transfer).
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۳ (Immutable Ledger) و تکمیل محدودیت شناخته‌شدهٔ لاگ #۱۷:</b></para>
/// <para><b>سناریوی کامل این Handler:</b></para>
/// <list type="number">
/// <item>رکورد ورودی (هرکدام از TransferOut یا TransferIn) با شناسهٔ داده‌شده پیدا می‌شود.</item>
/// <item>بررسی می‌شود که این تراکنش از نوع Transfer باشد (در غیر این صورت خطا).</item>
/// <item>طرف مقابل جفت Transfer از طریق <see cref="StockMovement.RelatedMovementId"/> پیدا می‌شود.</item>
/// <item>بررسی می‌شود که طرف مقابل نیز از نوع Transfer باشد (در غیر این صورت داده ناسازگار است).</item>
/// <item><c>outMovement</c> (خروج از مبدأ) و <c>inMovement</c> (ورود به مقصد) تفکیک می‌شوند.</item>
/// <item>دسترسی نوشتن کاربر به <b>هر دو</b> انبار (مبدأ و مقصد) با <see cref="IResourceAccessChecker"/> بررسی می‌شود
/// (همان الگوی <see cref="TransferStockHandler"/>).</item>
/// <item>بررسی می‌شود که این جفت Transfer قبلاً برگشت (Reversal) نخورده باشد
/// (جلوگیری از Reversal دوگانه).</item>
/// <item>کفایت موجودی در انبار <b>مقصد</b> (که در برگشت باید کاهش یابد) بررسی می‌شود.</item>
/// <item>دو رکورد اصلاحی جدید (یکی در هر انبار) با جهت مخالف و <see cref="ReferenceType.Reversal"/>
/// ساخته می‌شوند.</item>
/// <item>هر دو رکورد در یک <see cref="SaveChangesAsync"/> واحد ذخیره می‌شوند (اتمی بودن).</item>
/// </list>
/// <para/>
/// <b>قوانین Business (مطابق با سند ۳، بخش ۳ و ۷.۳):</b>
/// <list type="bullet">
/// <item><b>Immutable Ledger:</b> تراکنش‌های اصلی هرگز ویرایش یا حذف نمی‌شوند.
/// اصلاح فقط از طریق ثبت تراکنش‌های جدید با جهت مخالف انجام می‌شود.</item>
/// <item><b>اتمی بودن (Atomicity):</b> هر دو تراکنش اصلاحی (در مبدأ و مقصد) باید با هم موفق
/// یا با هم شکست بخورند. این کار با یک <see cref="SaveChangesAsync"/> واحد تضمین می‌شود.</item>
/// <item><b>جلوگیری از Reversal دوگانه:</b> یک انتقال فقط یک‌بار قابل برگشت است.</item>
/// <item><b>بررسی کفایت موجودی:</b> در برگشت، انباری که قبلاً <b>مقصد</b> بوده (ورود داشته)
/// باید کاهش یابد، بنابراین باید موجودی کافی داشته باشد.</item>
/// <item><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Stock_Reverse</c> — فقط Admin.</item>
/// <item><b>دسترسی به انبارها:</b> کاربر باید به هر دو انبار (مبدأ و مقصد) دسترسی نوشتن داشته باشد.</item>
/// </list>
/// <para/>
/// <b>چرا <c>outMovement</c> و <c>inMovement</c> اینجا صریح تفکیک می‌شوند (نه استفاده مستقیم از first/second):</b>
/// بقیهٔ منطق (کدام طرف باید کاهش پیدا کند در اصلاح) به جهت دقیق هرکدام وابسته است،
/// نه به این‌که کدام «اول» پیدا شده. تفکیک صریح باعث خوانایی بیشتر و جلوگیری از اشتباه می‌شود.
/// <para/>
/// <b>چرا هر دو رکورد جدید قبل از هر SaveChangesAsync ساخته می‌شوند (همان الگوی TransferStockHandler):</b>
/// طبق طراحی <see cref="AuditableEntity"/>، فیلد <c>Id</c> با <c>Guid.NewGuid()</c>
/// در Property Initializer مقداردهی می‌شود. بنابراین <c>Id</c> هر دو از لحظهٔ Create
/// در دسترس است و نیازی به رفت‌وبرگشت میانی به دیتابیس نیست.
/// <para/>
/// <b>تفاوت با <see cref="AdjustStockCommand"/>:</b>
/// <list type="bullet">
/// <item><see cref="AdjustStockCommand"/>: یک تنظیم دستی مستقل روی یک انبار.</item>
/// <item><see cref="ReverseTransferHandler"/>: یک برگشت کامل یک انتقال، که هر دو انبار
/// را به‌طور هم‌زمان و اتمیک اصلاح می‌کند.</item>
/// </list>
/// <para/>
/// <b>Edge Cases پوشش‌داده‌شده:</b>
/// <list type="bullet">
/// <item><b>تراکنش ورودی وجود ندارد:</b> خطای «تراکنش انتقال مورد نظر یافت نشد.»</item>
/// <item><b>تراکنش از نوع Transfer نیست:</b> خطای «این تراکنش بخشی از یک انتقال بین انبار نیست.»</item>
/// <item><b>طرف مقابل یافت نشد:</b> خطای «طرف مقابل این انتقال یافت نشد — داده ناسازگار است.»</item>
/// <item><b>طرف مقابل از نوع Transfer نیست:</b> خطای «طرف مقابل این انتقال از نوع Transfer نیست — داده ناسازگار است.»</item>
/// <item><b>عدم دسترسی به مبدأ یا مقصد:</b> خطاهای دسترسی مربوطه.</item>
/// <item><b>انتقال قبلاً برگشت خورده:</b> خطای «این انتقال قبلاً اصلاح (Reverse) شده است.»</item>
/// <item><b>موجودی ناکافی در مقصد:</b> خطای «موجودی انبار مقصد کافی برای اصلاح این انتقال نیست...»</item>
/// <item><b>Race Condition:</b> با <see cref="ITransactionalRequest"/> و سطح
/// <see cref="IsolationLevel.Serializable"/> مدیریت می‌شود.</item>
/// </list>
/// </remarks>
public sealed class ReverseTransferHandler(
    IApplicationDbContext dbContext,
    IResourceAccessChecker resourceAccessChecker,
     IStockLevelQueryService stockLevelQueryService)  // ⬅️ اضافه شد
    : IRequestHandler<ReverseTransferCommand, Result>
{
    /// <summary>
    /// اجرای منطق اصلاح (Reversal) یک انتقال کامل بین دو انبار.
    /// </summary>
    /// <param name="request">دستور (Command) حاوی شناسهٔ یکی از دو طرف انتقال و دلیل اختیاری</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="Result.Success"/>.
    /// در صورت شکست: <see cref="Result.Failure"/> با پیام خطای مناسب.
    /// </returns>
    public async Task<Result> Handle(ReverseTransferCommand request, CancellationToken cancellationToken)
    {
        // ================================================================
        // مرحله ۱: بارگذاری تراکنش ورودی (هرکدام از TransferOut یا TransferIn)
        // ================================================================
        var firstMovement = await dbContext.StockMovements
            .FirstOrDefaultAsync(m => m.Id == request.AnyMovementIdFromTheTransferPair, cancellationToken);

        if (firstMovement is null)
            return Result.Failure("تراکنش انتقال مورد نظر یافت نشد.");

        // ================================================================
        // مرحله ۲: بررسی اینکه تراکنش از نوع Transfer باشد
        // ================================================================
        if (firstMovement.MovementType is not (MovementType.TransferIn or MovementType.TransferOut))
            return Result.Failure("این تراکنش بخشی از یک انتقال بین انبار نیست.");


        // ================================================================
        // مرحله ۳: پیدا کردن طرف مقابل جفت Transfer
        // ================================================================
        // ⚠️ رفع باگ Critical (بررسی خارجی + توافق نهایی این گفتگو):
        //
        // در TransferStockHandler اتصال RelatedMovementId فقط یک‌طرفه است:
        //   • TransferIn.RelatedMovementId  = transferOut.Id
        //   • TransferOut.RelatedMovementId = null
        //
        // نسخه‌ی قبلی فقط این را جستجو می‌کرد:
        //   m.Id == firstMovement.RelatedMovementId
        // اگر کاربر شناسه‌ی TransferOut را می‌فرستاد، Related خالی بود و همیشه
        // «طرف مقابل یافت نشد» برمی‌گشت — در حالی که داده سالم بود.
        //
        // راه‌حل نهایی: Lookup دوطرفه در لایه‌ی خواندن — بدون Reflection،
        // بدون تغییر StockMovement.Create، بدون Migration.
        // دادهٔ قدیم و جدید هر دو پوشش داده می‌شوند.
        // ================================================================
        StockMovement? secondMovement;

        if (firstMovement.RelatedMovementId.HasValue)
        {
            // مسیر رایج: ورودی TransferIn → لینک مستقیم به TransferOut
            secondMovement = await dbContext.StockMovements
                .FirstOrDefaultAsync(
                    m => m.Id == firstMovement.RelatedMovementId.Value,
                    cancellationToken);
        }
        else
        {
            // مسیر TransferOut: Related خالی است → رکوردی که به این Id اشاره کرده
            secondMovement = await dbContext.StockMovements
                .FirstOrDefaultAsync(
                    m => m.RelatedMovementId == firstMovement.Id
                         && (m.MovementType == MovementType.TransferIn
                             || m.MovementType == MovementType.TransferOut),
                    cancellationToken);
        }

        if (secondMovement is null)
            return Result.Failure("طرف مقابل این انتقال یافت نشد — داده ناسازگار است.");

        // ================================================================
        // مرحله ۴: بررسی اینکه طرف مقابل نیز از نوع Transfer باشد
        // ================================================================
        if (secondMovement.MovementType is not (MovementType.TransferIn or MovementType.TransferOut))
            return Result.Failure("طرف مقابل این انتقال از نوع Transfer نیست — داده ناسازگار است.");

        // ================================================================
        // مرحله ۵: تفکیک outMovement (خروج از مبدأ) و inMovement (ورود به مقصد)
        // ================================================================
        // ⚠️ چرا outMovement/inMovement اینجا صریح تفکیک می‌شوند (نه استفاده
        // مستقیم از first/second): بقیهٔ منطق (کدام طرف باید کاهش پیدا
        // کند در اصلاح) به جهت دقیق هرکدام وابسته است، نه به این‌که کدام
        // «اول» پیدا شده.
        // ================================================================
        var outMovement = firstMovement.MovementType == MovementType.TransferOut
            ? firstMovement
            : secondMovement;

        var inMovement = firstMovement.MovementType == MovementType.TransferIn
            ? firstMovement
            : secondMovement;

        // ================================================================
        // مرحله ۶: بررسی دسترسی نوشتن به انبار مبدأ (outMovement)
        // ================================================================
        // ⚠️ طبق سند ۲، بخش ۷ (مدیریت دسترسی سطح منبع)، کاربر باید به
        // انبار مبدأ دسترسی نوشتن داشته باشد.
        // ================================================================
        var hasSourceAccess = await resourceAccessChecker.HasAccessAsync(
            ResourceType.Warehouse,
            outMovement.WarehouseId,
            requireWriteAccess: true,
            cancellationToken);

        if (!hasSourceAccess)
            return Result.Failure("شما به انبار مبدأ این انتقال دسترسی ندارید.");

        // ================================================================
        // مرحله ۷: بررسی دسترسی نوشتن به انبار مقصد (inMovement)
        // ================================================================
        var hasDestinationAccess = await resourceAccessChecker.HasAccessAsync(
            ResourceType.Warehouse,
            inMovement.WarehouseId,
            requireWriteAccess: true,
            cancellationToken);

        if (!hasDestinationAccess)
            return Result.Failure("شما به انبار مقصد این انتقال دسترسی ندارید.");

        // ================================================================
        // مرحله ۸: جلوگیری از Reversal دوگانه (Double Reversal)
        // ================================================================
        // ⚠️ چرا این چک لازم است (جلوگیری از Reversal دوگانه):
        // بدون آن، یک کاربر می‌توانست چند بار روی یک انتقال Reverse بزند
        // و موجودی را به‌طور نامحدود دستکاری کند.
        // 
        // یک تراکنش Reversal با دو شرط شناسایی می‌شود:
        // 1. RelatedMovementId == شناسهٔ یکی از دو طرف انتقال
        // 2. ReferenceType == ReferenceType.Reversal
        // ================================================================
        var alreadyReversed = await dbContext.StockMovements
            .AnyAsync(
                m => (m.RelatedMovementId == outMovement.Id
                      || m.RelatedMovementId == inMovement.Id)
                     && m.ReferenceType == ReferenceType.Reversal,
                cancellationToken);

        if (alreadyReversed)
            return Result.Failure("این انتقال قبلاً اصلاح (Reverse) شده است.");

        // ================================================================
        // مرحله ۹: بررسی کفایت موجودی در انبار مقصد (برای کاهش در برگشت)
        // ================================================================
        // ⚠️ طبق اصلاح Reverse، حالا انباری که قبلاً «مقصد» بود (inMovement.WarehouseId)
        // باید کاهش پیدا کند — پس باید موجودی کافی برای همین کاهش داشته باشد.
        // 
        // توجه: انبار مبدأ (outMovement.WarehouseId) در برگشت افزایش می‌یابد
        // و نیازی به چک کفایت ندارد (افزایش همیشه ممکن است).
        // ================================================================
        //  بررسی کفایت موجودی در انبار مقصد
        var destinationCurrentStock = await stockLevelQueryService.GetCurrentStockAsync(
            inMovement.ProductId,
            inMovement.WarehouseId,
            cancellationToken);

        if (destinationCurrentStock < inMovement.Quantity)
            return Result.Failure(
                $"موجودی انبار مقصد کافی برای اصلاح این انتقال نیست. موجود: {destinationCurrentStock}، مقدار لازم: {inMovement.Quantity}");

        // ================================================================
        // مرحله ۱۰: ایجاد دو تراکنش اصلاحی جدید (Reversal)
        // ================================================================
        // ⚠️ چرا هر دو رکورد جدید قبل از هر SaveChangesAsync ساخته می‌شوند
        // (همان الگوی TransferStockHandler): Id هر دو از لحظهٔ Create
        // در دسترس است، نیاز به رفت‌وبرگشت میانی نیست.
        // 
        // نگاشت جهت‌ها:
        // - TransferOut → TransferIn (برگشت خروج، یعنی ورود مجدد به مبدأ)
        // - TransferIn → TransferOut (برگشت ورود، یعنی خروج از مقصد)
        // 
        // هر دو با ReferenceType.Reversal ثبت می‌شوند و به تراکنش اصلی ارجاع می‌دهند.
        // ================================================================
        var reverseOfOut = StockMovement.Create(
            productId: outMovement.ProductId,
            warehouseId: outMovement.WarehouseId,
            storageLocationId: outMovement.StorageLocationId,
            movementType: MovementType.TransferIn, // معکوس TransferOut
            quantity: outMovement.Quantity,
            unitCost: outMovement.UnitCost, // حفظ Snapshot قیمت اصلی
            referenceType: ReferenceType.Reversal,
            referenceId: outMovement.Id,
            relatedMovementId: outMovement.Id,
            note: request.Reason ?? $"اصلاح انتقال {outMovement.Id}");

        var reverseOfIn = StockMovement.Create(
            productId: inMovement.ProductId,
            warehouseId: inMovement.WarehouseId,
            storageLocationId: inMovement.StorageLocationId,
            movementType: MovementType.TransferOut, // معکوس TransferIn
            quantity: inMovement.Quantity,
            unitCost: inMovement.UnitCost, // حفظ Snapshot قیمت اصلی
            referenceType: ReferenceType.Reversal,
            referenceId: inMovement.Id,
            relatedMovementId: inMovement.Id,
            note: request.Reason ?? $"اصلاح انتقال {inMovement.Id}");

        // ================================================================
        // مرحله ۱۱: افزودن هر دو رکورد و ذخیره‌سازی در یک تراکنش واحد
        // ================================================================
        // ⚠️ چرا یک SaveChangesAsync واحد (نه دو تای جداگانه):
        // - هر دو رکورد وابسته به هم هستند و باید با هم موفق یا با هم شکست بخورند.
        // - یک Round-trip به دیتابیس، کارایی بالاتری نسبت به دو Round-trip جداگانه دارد.
        // - از بروز وضعیت ناسازگار (Inconsistent State) جلوگیری می‌کند.
        // ================================================================
        dbContext.StockMovements.Add(reverseOfOut);
        dbContext.StockMovements.Add(reverseOfIn);

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}