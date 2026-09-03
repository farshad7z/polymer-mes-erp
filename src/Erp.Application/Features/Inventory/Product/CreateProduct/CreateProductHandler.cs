using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Domain.Entities.Inventory;
using Erp.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Inventory.Products.CreateProduct;

/// <summary>
/// پردازشگر (Handler) برای <see cref="CreateProductCommand"/> که عملیات
/// ثبت یک کالای جدید را با تمام وابستگی‌های آن انجام می‌دهد.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۷.۱ (ایجاد کالا) — نسخه‌ی نهایی، اصلاح‌شده طبق دو یافته‌ی
/// این گفتگو که Grok جا انداخته بود:</b></para>
/// <para><b>اصلاح #۱ — حذف ITenantProvider مرده:</b></para>
/// نسخه‌ی قبلی این Handler یک <see cref="ITenantProvider"/> در Constructor تزریق می‌کرد
/// که هیچ‌جای بدنه استفاده نمی‌شد — <c>TenantId</c> خودکار توسط
/// <see cref="AuditableEntitySaveChangesInterceptor"/> (سند ۲، بخش ۸) پر می‌شود،
/// نیازی به خواندن دستی آن در این Handler نبود.
/// این اصلاح باعث کاهش وابستگی‌های غیرضروری و ساده‌سازی کد شده است.
/// <para/>
/// <b>اصلاح #۲ — محافظت در برابر Race Condition روی SKU (TOCTOU):</b>
/// نسخه‌ی قبلی فقط با یک <see cref="AnyAsync"/> («آیا SKU از قبل هست؟») چک می‌کرد،
/// بدون محافظت در برابر این سناریو: دو درخواست هم‌زمان با SKU یکسان، هر دو از <c>AnyAsync</c>
/// رد می‌شوند (چون هنوز هیچ‌کدام واقعاً درج نشده)، هر دو تلاش به <see cref="SaveChangesAsync"/>
/// می‌زنند، و یکی‌شان با یک <see cref="DbUpdateException"/> خام (نقض
/// <c>UX_Products_TenantId_Sku</c> که در <see cref="ProductConfiguration"/> تعریف شده)
/// می‌ترکد — نه یک پیام Business تمیز. این یک کلاسیک <b>Time-of-Check-to-Time-of-Use (TOCTOU)</b> است.
/// <para/>
/// <b>چرا این با یک try-catch ساده حل شد، نه با <see cref="ITransactionalRequest"/> / Serializable:</b>
/// چون این فقط یک عملیات Insert تک‌مرحله‌ای است (نه یک Read-Modify-Write چندمرحله‌ای مثل تنظیم موجودی)؛
/// خود Unique Constraint دیتابیس، آخرین و مطمئن‌ترین خط دفاعی است — کار ما فقط تبدیل خطای خام
/// آن به یک پیام قابل‌فهم است، نه جلوگیری کامل از وقوعش (که اصلاً لازم نیست، چون <c>AnyAsync</c>
/// اولیه اکثر موارد عادی را از قبل رد می‌کند و فقط پنجره‌ی نادر هم‌زمانی واقعی باید توسط این
/// <c>catch</c> مدیریت شود).
/// <para/>
/// <b>سناریوی کامل این Handler:</b>
/// <list type="number">
/// <item>اعتبارسنجی یکتایی SKU در سطح Tenant (با <see cref="AnyAsync"/>)</item>
/// <item>اعتبارسنجی وجود واحد اندازه‌گیری پایه (<see cref="UnitOfMeasure"/>)</item>
/// <item>اعتبارسنجی وجود دسته‌بندی (<see cref="ProductCategory"/>)</item>
/// <item>ساخت Value Object <see cref="Money"/> از قیمت و ارز</item>
/// <item>ساخت موجودیت <see cref="Product"/> با استفاده از Factory Method</item>
/// <item>ایجاد خودکار یک <see cref="ProductUnitConversion"/> پیش‌فرض (واحد پایه به خودش، ضریب ۱)
/// به‌عنوان پیش‌فرض خرید و فروش (طبق سند ۳، بخش ۴)</item>
/// <item>ذخیره‌سازی در دیتابیس با محافظت در برابر Race Condition (try-catch)</item>
/// </list>
/// <para/>
/// <b>سناریوهای موفق (Success Scenarios):</b>
/// <list type="bullet">
/// <item>ثبت یک کالای جدید با SKU یکتا، واحد پایه و دسته‌بندی معتبر.</item>
/// <item>ثبت کالا با توضیحات و بارکد اختیاری.</item>
/// <item>ثبت کالا با قیمت خرید و حداقل موجودی مشخص.</item>
/// </list>
/// <para/>
/// <b>سناریوهای خطا (Error Scenarios):</b>
/// <list type="bullet">
/// <item><b>SKU تکراری (تشخیص در AnyAsync):</b> کد کالا قبلاً در این شرکت ثبت شده است.
/// پیام: «کد کالا (SKU) تکراری است.»</item>
/// <item><b>SKU تکراری (تشخیص در try-catch به‌دلیل Race Condition):</b> دو درخواست هم‌زمان
/// با SKU یکسان ارسال شده‌اند. یکی موفق و دیگری با پیام یکسان شکست می‌خورد.
/// پیام: «کد کالا (SKU) تکراری است.»</item>
/// <item><b>واحد اندازه‌گیری نامعتبر:</b> شناسهٔ واحد پایه در دیتابیس وجود ندارد.
/// پیام: «واحد اندازه‌گیری انتخاب‌شده معتبر نیست.»</item>
/// <item><b>دسته‌بندی نامعتبر:</b> شناسهٔ دسته‌بندی در دیتابیس وجود ندارد.
/// پیام: «دسته‌بندی انتخاب‌شده معتبر نیست.»</item>
/// <item><b>قیمت منفی یا ارز نامعتبر:</b> توسط <see cref="Money.Create"/> با
/// <see cref="ArgumentException"/> بررسی می‌شود (که توسط <see cref="GlobalExceptionHandler"/>
/// مدیریت می‌شود).</item>
/// <item><b>نام یا SKU خالی:</b> توسط <see cref="Product.Create"/> با
/// <see cref="ArgumentException"/> بررسی می‌شود.</item>
/// <item><b>MinimumStockLevel منفی:</b> توسط <see cref="Product.Create"/> با
/// <see cref="ArgumentException"/> بررسی می‌شود.</item>
/// </list>
/// <para/>
/// <b>Edge Cases پوشش‌داده‌شده:</b>
/// <list type="bullet">
/// <item><b>هم‌زمانی (Concurrency):</b> دو درخواست هم‌زمان با SKU یکسان —
/// یکی موفق و دیگری با پیام خطای تمیز شکست می‌خورد.</item>
/// <item><b>Tenant Isolation:</b> Global Query Filter به‌صورت خودکار روی
/// همهٔ کوئری‌ها اعمال می‌شود (بر اساس <c>TenantId</c> از <see cref="ITenantProvider"/>).</item>
/// <item><b>SKU با حروف بزرگ/کوچک:</b> مقایسه به‌صورت حساس به حروف (Case-Sensitive)
/// انجام می‌شود (طبق استاندارد دیتابیس).</item>
/// <item><b>توضیحات و بارکد خالی:</b> هر دو فیلد اختیاری هستند و <c>null</c>
/// پذیرفته می‌شود.</item>
/// <item><b>واحد پایه ناموجود:</b> قبل از ایجاد Product بررسی می‌شود.</item>
/// <item><b>دسته‌بندی ناموجود:</b> قبل از ایجاد Product بررسی می‌شود.</item>
/// </list>
/// <para/>
/// <b>وابستگی‌ها و امنیت:</b>
/// <list type="bullet">
/// <item><see cref="IApplicationDbContext"/>: دسترسی به داده‌ها با رعایت Multi-Tenancy.</item>
/// <item><see cref="Money"/>: Value Object برای جلوگیری از خطاهای محاسباتی ارز.</item>
/// <item><see cref="Product.Create"/>: Factory Method با اعتبارسنجی‌های Domain.</item>
/// <item><see cref="ProductUnitConversion.Create"/>: Factory Method برای ایجاد تبدیل پیش‌فرض.</item>
/// <item><see cref="DbUpdateException"/>: مدیریت Race Condition و تبدیل خطای خام به پیام Business.</item>
/// </list>
/// <para/>
/// <b>نکتهٔ معماری (رفع Gap #۵ کشف‌شده توسط Grok):</b>
/// طبق سند ۳ (بخش ۴ - تبدیل واحد)، هر Product باید از همان لحظه‌ی ایجاد،
/// حداقل یک <see cref="ProductUnitConversion"/> با <c>IsDefaultForPurchase = true</c>
/// و یک با <c>IsDefaultForSale = true</c> داشته باشد. این Handler با ایجاد خودکار
/// یک تبدیل (واحد پایه به خودش با ضریب ۱)، این Gap را برطرف می‌کند.
/// </remarks>
public sealed class CreateProductHandler(
    IApplicationDbContext dbContext)
    : IRequestHandler<CreateProductCommand, Result<CreateProductResponse>>
{
    /// <summary>
    /// اجرای منطق ثبت کالای جدید.
    /// </summary>
    /// <param name="request">دستور (Command) حاوی اطلاعات کالای جدید</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="Result{T}.Success"/> با <see cref="CreateProductResponse"/>
    /// شامل شناسه، SKU و نام کالا.
    /// در صورت شکست: <see cref="Result{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    public async Task<Result<CreateProductResponse>> Handle(
        CreateProductCommand request,
        CancellationToken cancellationToken)
    {
        // ================================================================
        // مرحله ۱: اعتبارسنجی یکتایی SKU در سطح Tenant
        // ================================================================
        // ⚠️ توجه: Global Query Filter به‌صورت خودکار TenantId را اعمال می‌کند،
        // بنابراین این کوئری فقط SKUهای همان شرکت جاری را بررسی می‌کند.
        // این چک اولین خط دفاعی است و اکثر موارد تکراری را در شرایط عادی رد می‌کند.
        var skuTaken = await dbContext.Products
            .AnyAsync(p => p.Sku == request.Sku, cancellationToken);

        if (skuTaken)
            return Result<CreateProductResponse>.Failure("کد کالا (SKU) تکراری است.");

        // ================================================================
        // مرحله ۲: اعتبارسنجی وجود واحد اندازه‌گیری پایه
        // ================================================================
        // ⚠️ توجه: واحدهای اندازه‌گیری می‌توانند سراسری (TenantId=null) یا
        // اختصاصی (TenantId مقداردار) باشند. این کوئری هر دو را بررسی می‌کند
        // (بدون نیاز به فیلتر TenantId صریح، چون Filter روی TenantEntityها
        // اعمال نمی‌شود؛ اما واحد سراسری همیشه قابل‌دسترس است).
        var unitExists = await dbContext.UnitsOfMeasure
            .AnyAsync(u => u.Id == request.BaseUnitOfMeasureId, cancellationToken);

        if (!unitExists)
            return Result<CreateProductResponse>.Failure("واحد اندازه‌گیری انتخاب‌شده معتبر نیست.");

        // ================================================================
        // مرحله ۳: اعتبارسنجی وجود دسته‌بندی
        // ================================================================
        // ⚠️ توجه: دسته‌بندی‌ها از TenantEntity ارث‌بری می‌کنند و Global
        // Query Filter به‌صورت خودکار فقط دسته‌بندی‌های Tenant جاری را برمی‌گرداند.
        var categoryExists = await dbContext.ProductCategories
            .AnyAsync(c => c.Id == request.CategoryId, cancellationToken);

        if (!categoryExists)
            return Result<CreateProductResponse>.Failure("دسته‌بندی انتخاب‌شده معتبر نیست.");

        // ================================================================
        // مرحله ۴: ساخت Value Object Money از قیمت و ارز
        // ================================================================
        // ⚠️ توجه: Money.Create اعتبارسنجی‌های زیر را انجام می‌دهد:
        // - مبلغ نمی‌تواند منفی باشد.
        // - کد ارز باید دقیقاً ۳ حرف و مطابق با ISO 4217 باشد.
        // - مقدار به ۴ رقم اعشار گرد می‌شود (طبق استاندارد پروژه).
        var costPrice = Money.Create(request.CostPriceAmount, request.CurrencyCode);

        // ================================================================
        // مرحله ۵: ساخت موجودیت Product با استفاده از Factory Method
        // ================================================================
        // ⚠️ توجه: Product.Create اعتبارسنجی‌های زیر را انجام می‌دهد:
        // - SKU و Name نمی‌توانند خالی باشند.
        // - MinimumStockLevel نمی‌تواند منفی باشد.
        var product = Product.Create(
            sku: request.Sku,
            name: request.Name,
            description: request.Description,
            barcode: request.Barcode,
            categoryId: request.CategoryId,
            baseUnitOfMeasureId: request.BaseUnitOfMeasureId,
            costPrice: costPrice,
            minimumStockLevel: request.MinimumStockLevel);

        // افزودن Product به DbContext (وضعیت Added)
        dbContext.Products.Add(product);

        // ================================================================
        // مرحله ۶: ایجاد خودکار ProductUnitConversion پیش‌فرض (رفع Gap #۵)
        // ================================================================
        // ⚠️ اهمیت این بخش (طبق بررسی Grok):
        // طبق سند ۳ (بخش ۴)، هر Product باید حداقل یک واحد پیش‌فرض برای
        // خرید و یک واحد پیش‌فرض برای فروش داشته باشد. با ایجاد یک تبدیل
        // (واحد پایه به خودش با ضریب ۱) که هم برای خرید و هم برای فروش
        // پیش‌فرض است، این Gap برطرف می‌شود.
        var defaultConversion = ProductUnitConversion.Create(
            productId: product.Id,
            unitOfMeasureId: request.BaseUnitOfMeasureId,
            conversionFactor: 1m,
            isDefaultForPurchase: true,
            isDefaultForSale: true);

        // افزودن تبدیل پیش‌فرض به DbContext
        dbContext.ProductUnitConversions.Add(defaultConversion);

        // ================================================================
        // مرحله ۷: ذخیره‌سازی در دیتابیس با محافظت در برابر Race Condition
        // ================================================================
        try
        {
            // ذخیره‌سازی Product و ProductUnitConversion در یک تراکنش واحد
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // ================================================================
            // ⚠️ نقطه‌ی حیاتی این اصلاح (TOCTOU - Time-of-Check-to-Time-of-Use):
            // این دقیقاً پنجره‌ی نادر هم‌زمانی است که چک AnyAsync بالا نتوانست
            // بگیرد (دو درخواست هم‌زمان، هر دو AnyAsync را رد کردند).
            // Unique Constraint دیتابیس (UX_Products_TenantId_Sku) این تلاش دوم
            // را رد کرده — این Handler آن Exception خام را می‌گیرد و به همان
            // پیام تمیز Business تبدیل می‌کند که کاربر انتظارش را دارد.
            // ================================================================
            return Result<CreateProductResponse>.Failure("کد کالا (SKU) تکراری است.");
        }

        // ================================================================
        // مرحله ۸: بازگرداندن پاسخ موفقیت‌آمیز
        // ================================================================
        return Result<CreateProductResponse>.Success(
            new CreateProductResponse(product.Id, product.Sku, product.Name));
    }
}