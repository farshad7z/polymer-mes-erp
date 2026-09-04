using Erp.Shared.Contracts.Inventory;
using Erp.Web.Common;

namespace Erp.Web.Features.Inventory;

// ============================================================================
// لایه: Presentation (Blazor Web) - سرویس‌های کلاینت HTTP
// مطابق با: سند ۱ (معماری لایه‌ها)، سند ۲ (الگوی Result)، سند ۳ (ماژول انبار)
// ============================================================================

/// <summary>
/// سرویس ارتباط با ماژول انبار (Inventory) در لایه Presentation — مسئول تمام عملیات HTTP مربوط به
/// کالاها، انبارها، دسته‌بندی‌ها، واحدهای اندازه‌گیری و تراکنش‌های موجودی.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۱ (معماری لایه‌ها) و سند ۳ (ماژول انبار و موجودی):</b></para>
/// <para><b>۱. جایگاه در معماری:</b></para>
/// این اینترفیس دقیقاً مطابق با الگوی <see cref="IRoleService"/> و <see cref="IUserService"/> طراحی شده است 
/// و به‌عنوان یک <b>Protocol Adapter</b> در لایه Web عمل می‌کند. طبق قانون سخت‌گیرانهٔ سند ۱، لایهٔ <c>Erp.Web</c> 
/// هرگز نباید مستقیماً به <c>Erp.Application</c> یا <c>Erp.Domain</c> رفرنس بدهد؛ بنابراین، این سرویس 
/// صرفاً از Contractهای تعریف‌شده در <c>Erp.Shared</c> برای ارتباط با <see cref="ErpApiClient"/> استفاده می‌کند.
/// <para/>
/// <b>۲. تصمیمات معماری (Why):</b>
/// <list type="bullet">
/// <item><b>استفاده از <see cref="ApiResult{T}"/> و <see cref="ApiResult"/>:</b> مدیریت خطاها در سطح UI باید یکنواخت باشد. 
/// این سرویس هرگز <c>Exception</c> پرتاب نمی‌کند (مگر در موارد قطعی شبکه)، بلکه خطاهای Business (مثل ۴۰۰ یا ۴۰۳) 
/// را در قالب <c>ApiResult.Failure</c> برمی‌گرداند تا کامپوننت‌های Blazor بتوانند پیام‌های فارسی را به‌راحتی در <c>Snackbar</c> نمایش دهند.</item>
/// <item><b>پارامتر <see cref="CancellationToken"/> در تمام متدها:</b> برای پشتیبانی از لغو عملیات (Cancellation) 
/// هنگام بسته‌شدن صفحه یا navigation کاربر، که از هدررفتن منابع سرور و Race Condition در UI جلوگیری می‌کند.</item>
/// <item><b>عدم وجود منطق Business:</b> این سرویس فقط یک Pass-through برای HTTP است. تمام قوانین اعتبارسنجی و بیزینسی 
/// در Backend (لایه Application) اجرا می‌شوند.</item>
/// </list>
/// </remarks>
public interface IInventoryService
{
    // ================================================================
    // بخش ۱: مدیریت کالاها (Products)
    // ================================================================

    /// <summary>
    /// دریافت لیست تمام کالاهای شرکت جاری (برای نمایش در جداول و لیست‌ها).
    /// </summary>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با لیستی از <see cref="ProductListItemResponse"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>Endpoint:</b> <c>GET /api/v1/inventory/products</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Product_View</c></para>
    /// <para><b>نکتهٔ امنیتی:</b> لیست بر اساس <c>TenantId</c> کاربر جاری در Backend فیلتر می‌شود (Global Query Filter).</para>
    /// </remarks>
    Task<ApiResult<List<ProductListItemResponse>>> GetProductsAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// ایجاد یک کالای جدید در سیستم.
    /// </summary>
    /// <param name="request">داده‌های کالای جدید (SKU، نام، قیمت، واحد پایه و ...).</param>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با <see cref="CreateProductResponse"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>Endpoint:</b> <c>POST /api/v1/inventory/products</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Product_Create</c></para>
    /// <para><b>قوانین Business (بررسی‌شده در Backend):</b></para>
    /// <list type="bullet">
    /// <item>SKU باید در سطح Tenant یکتا باشد.</item>
    /// <item>یک <c>ProductUnitConversion</c> پیش‌فرض (واحد پایه به خودش، ضریب ۱) به‌طور خودکار ایجاد می‌شود.</item>
    /// </list>
    /// <para/>
    /// <b>خطاهای احتمالی:</b>
    /// <list type="bullet">
    /// <item><b>400 Bad Request:</b> SKU تکراری، یا اشاره به Category/Unit نامعتبر.</item>
    /// </list>
    /// </remarks>
    Task<ApiResult<CreateProductResponse>> CreateProductAsync(
        CreateProductRequest request,
        CancellationToken cancellationToken = default);

    // ================================================================
    // بخش ۲: مدیریت انبارها (Warehouses)
    // ================================================================

    /// <summary>
    /// دریافت لیست انبارهایی که کاربر جاری به آن‌ها دسترسی دارد.
    /// </summary>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با لیستی از <see cref="WarehouseListItemResponse"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>Endpoint:</b> <c>GET /api/v1/inventory/warehouses</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Warehouse_View</c></para>
    /// <para><b>نکتهٔ امنیتی حیاتی (طبق سند ۲، بخش ۷):</b> لیست در Backend بر اساس <c>UserWarehouseAccess</c> 
    /// فیلتر می‌شود. کاربر فقط انبارهای مجاز خود را می‌بیند (Data Leak Prevention).</para>
    /// </remarks>
    Task<ApiResult<List<WarehouseListItemResponse>>> GetWarehousesAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// ایجاد یک انبار جدید در سیستم.
    /// </summary>
    /// <param name="request">داده‌های انبار جدید (نام، کد، آدرس، وضعیت پیش‌فرض).</param>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با <see cref="CreateWarehouseResponse"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>Endpoint:</b> <c>POST /api/v1/inventory/warehouses</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Warehouse_Create</c></para>
    /// <para><b>قوانین Business:</b> کد (Code) انبار باید در سطح Tenant یکتا باشد.</para>
    /// </remarks>
    Task<ApiResult<CreateWarehouseResponse>> CreateWarehouseAsync(
        CreateWarehouseRequest request,
        CancellationToken cancellationToken = default);

    // ================================================================
    // بخش ۳: مدیریت دسته‌بندی‌ها و واحدها (Master Data / Dropdowns)
    // ================================================================

    /// <summary>
    /// ایجاد یک دسته‌بندی جدید برای کالاها (با پشتیبانی از ساختار درختی).
    /// </summary>
    /// <param name="request">داده‌های دسته‌بندی جدید (نام، والد اختیاری).</param>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با <see cref="CreateProductCategoryResponse"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>Endpoint:</b> <c>POST /api/v1/inventory/categories</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Category_Manage</c></para>
    /// <para><b>قوانین Business:</b> نام در سطح (ParentCategoryId, TenantId) باید یکتا باشد.</para>
    /// </remarks>
    Task<ApiResult<CreateProductCategoryResponse>> CreateCategoryAsync(
        CreateProductCategoryRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// دریافت لیست دسته‌بندی‌های کالاهای شرکت جاری — برای پر کردن Dropdown/ComboBox.
    /// </summary>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با لیستی از <see cref="CategoryOptionResponse"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>Endpoint:</b> <c>GET /api/v1/inventory/categories</c></para>
    /// <para><b>مجوز موردنیاز:</b> فقط احراز هویت (بدون Permission خاص) — طبق تصمیم معماری.</para>
    /// <para><b>سناریو:</b> پر کردن Dropdown انتخاب دسته‌بندی در فرم ایجاد/ویرایش کالا.</para>
    /// <para><b>نکتهٔ امنیتی:</b> دسته‌بندی‌ها داده‌های مرجع کم‌حساسیتی هستند و هر کاربر لاگین‌شده 
    /// باید بتواند آن‌ها را ببیند (بدون نیاز به Resource Access خاص).</para>
    /// </remarks>
    Task<ApiResult<List<CategoryOptionResponse>>> GetCategoriesAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// دریافت لیست واحدهای اندازه‌گیری (سراسری + اختصاصی شرکت) — برای پر کردن Dropdown.
    /// </summary>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با لیستی از <see cref="UnitOfMeasureOptionResponse"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>Endpoint:</b> <c>GET /api/v1/inventory/units-of-measure</c></para>
    /// <para><b>مجوز موردنیاز:</b> فقط احراز هویت.</para>
    /// <para><b>سناریو:</b> پر کردن Dropdown انتخاب واحد پایه در فرم ایجاد کالا.</para>
    /// <para><b>نکتهٔ فنی:</b> این لیست شامل واحدهای سراسری (مثل «کیلوگرم») و واحدهای اختصاصی 
    /// Tenant (مثل «کارتن ۲۴تایی») است که در Backend با یک Union Query ترکیب شده‌اند.</para>
    /// </remarks>
    Task<ApiResult<List<UnitOfMeasureOptionResponse>>> GetUnitsOfMeasureAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// ایجاد یک واحد اندازه‌گیری جدید (اختصاصی شرکت).
    /// </summary>
    /// <param name="request">داده‌های واحد جدید (نام، نماد، نوع).</param>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با <see cref="CreateUnitOfMeasureResponse"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>Endpoint:</b> <c>POST /api/v1/inventory/units-of-measure</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.UnitOfMeasure_Manage</c></para>
    /// <para><b>قوانین Business:</b> نام واحد باید در سطح Tenant یکتا باشد.</para>
    /// </remarks>
    Task<ApiResult<CreateUnitOfMeasureResponse>> CreateUnitOfMeasureAsync(
        CreateUnitOfMeasureRequest request,
        CancellationToken cancellationToken = default);

    // ================================================================
    // بخش ۴: تراکنش‌های موجودی (Stock Transactions)
    // ================================================================

    /// <summary>
    /// تنظیم دستی موجودی یک کالا در یک انبار مشخص (افزایش یا کاهش).
    /// </summary>
    /// <param name="request">داده‌های تنظیم موجودی (محصول، انبار، مقدار، جهت، توضیح).</param>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult.Success"/> (بدون داده - HTTP 204).
    /// در صورت شکست: <see cref="ApiResult.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>Endpoint:</b> <c>POST /api/v1/inventory/stock/adjust</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Stock_Adjust</c></para>
    /// <para><b>قوانین Business (طبق سند ۳، بخش ۷.۲):</b></para>
    /// <list type="bullet">
    /// <item>برای کاهش موجودی (<c>IsIncrease = false</c>)، باید موجودی کافی در انبار وجود داشته باشد.</item>
    /// <item><c>StorageLocationId</c> اختیاری است (برای ردیابی دقیق‌تر در سطح قفسه).</item>
    /// </list>
    /// <para/>
    /// <b>نکته:</b> این متد از <see cref="ApiResult{T}"/> استفاده نمی‌کند زیرا پاسخ موفقیت‌آمیز <c>204 No Content</c> است.
    /// </remarks>
    Task<ApiResult> AdjustStockAsync(
        AdjustStockRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// انتقال موجودی یک کالا از یک انبار به انبار دیگر.
    /// </summary>
    /// <param name="request">داده‌های انتقال (محصول، انبار مبدأ، انبار مقصد، مقدار، توضیح).</param>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult.Success"/> (بدون داده - HTTP 204).
    /// در صورت شکست: <see cref="ApiResult.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>Endpoint:</b> <c>POST /api/v1/inventory/stock/transfer</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Stock_Transfer</c></para>
    /// <para><b>قوانین Business (طبق سند ۳، بخش ۷.۴):</b></para>
    /// <list type="bullet">
    /// <item>کاربر باید به <b>هر دو انبار</b> (مبدأ و مقصد) دسترسی نوشتن (Resource Access) داشته باشد.</item>
    /// <item>دو تراکنش اتمی (<c>TransferOut</c> و <c>TransferIn</c>) در یک Transaction دیتابیسی ثبت می‌شوند.</item>
    /// </list>
    /// </remarks>
    Task<ApiResult> TransferStockAsync(
        TransferStockRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// دریافت موجودی لحظه‌ای یک کالا در یک انبار مشخص.
    /// </summary>
    /// <param name="productId">شناسهٔ کالا.</param>
    /// <param name="warehouseId">شناسهٔ انبار.</param>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با موجودی فعلی به‌صورت <see cref="decimal"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>Endpoint:</b> <c>GET /api/v1/inventory/stock/level?productId={productId}&amp;warehouseId={warehouseId}</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Stock_View</c></para>
    /// <para><b>نکتهٔ معماری:</b> موجودی در Backend از طریق SUM گرفتن روی <c>StockMovement</c>ها (با در نظر گرفتن جهت حرکت) 
    /// محاسبه می‌شود تا همیشه با دفتر رسمی (Ledger) هم‌خوان باشد.</para>
    /// </remarks>
    Task<ApiResult<decimal>> GetStockLevelAsync(
        Guid productId,
        Guid warehouseId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// اصلاح (Reversal) یک تراکنش موجودی اشتباه از طریق ثبت یک تراکنش معکوس.
    /// </summary>
    /// <param name="movementId">شناسه تراکنش اصلی که باید برگشت داده شود.</param>
    /// <param name="reason">دلیل تجاری یا عملیاتی اصلاح (اختیاری، برای ثبت در Audit).</param>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult.Success"/> (بدون داده).
    /// در صورت شکست: <see cref="ApiResult.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>Endpoint:</b> <c>POST /api/v1/inventory/stock/reverse</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Stock_Reverse</c> (معمولاً محدود به Admin).</para>
    /// <para><b>قوانین Business (طبق سند ۳، بخش ۷.۳ - اصل Immutable Ledger):</b></para>
    /// <list type="bullet">
    /// <item>تراکنش اصلی هرگز Update یا Delete نمی‌شود؛ بلکه یک رکورد جدید با جهت مخالف و <c>ReferenceType.Reversal</c> ثبت می‌گردد.</item>
    /// <item>امکان برگشت تراکنش‌های انتقال (Transfer) وجود ندارد (محدودیت آگاهانه برای جلوگیری از ناسازگاری دوطرفه).</item>
    /// <item>یک تراکنش فقط یک‌بار قابل برگشت است (جلوگیری از Reversal دوگانه).</item>
    /// </list>
    /// <para/>
    /// <b>خطاهای احتمالی (Business Errors):</b>
    /// <list type="bullet">
    /// <item><b>400 Bad Request:</b> تراکنش یافت نشد، قبلاً برگشت خورده، یا از نوع Transfer است.</item>
    /// <item><b>403 Forbidden:</b> کاربر مجوز <c>Stock_Reverse</c> یا دسترسی به انبار آن تراکنش را ندارد.</item>
    /// </list>
    /// </remarks>
    Task<ApiResult> ReverseStockMovementAsync(
        Guid movementId,
        string? reason,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// دریافت تاریخچه کامل تراکنش‌های موجودی (کاردکس کالا) برای یک کالا در یک انبار مشخص.
    /// </summary>
    /// <param name="productId">شناسه کالای مورد نظر.</param>
    /// <param name="warehouseId">شناسه انبار مورد نظر.</param>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با لیستی از <see cref="StockMovementHistoryItemResponse"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>Endpoint:</b> <c>GET /api/v1/inventory/stock/history?productId={productId}&amp;warehouseId={warehouseId}</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Stock_View</c></para>
    /// <para><b>سناریوی استفاده (طبق سند ۳، بخش ۶):</b></para>
    /// نمایش گزارش کاردکس کالا برای پیگیری ورود/خروج‌ها، محاسبه بهای تمام‌شده و بررسی اصلاحات.
    /// <para/>
    /// <b>نکات حیاتی UI:</b>
    /// <list type="bullet">
    /// <item><b>مقدار Quantity:</b> در پاسخ API همیشه <b>مثبت</b> است. لایه Presentation (Blazor) مسئول است تا بر اساس <c>MovementType</c>، علامت منفی را در ستون "خروج" اعمال کند.</item>
    /// <item><b>پرچم IsReversed:</b> نشان می‌دهد آیا این تراکنش خاص بعداً توسط یک عملیات اصلاحی خنثی شده است یا خیر (برای نمایش بصری خط‌خورده یا کم‌رنگ در UI).</item>
    /// </list>
    /// <para/>
    /// <b>خطاهای احتمالی:</b>
    /// <list type="bullet">
    /// <item><b>403 Forbidden:</b> کاربر دسترسی خواندن به انبار هدف را ندارد (Resource Access).</item>
    /// </list>
    /// </remarks>
    Task<ApiResult<List<StockMovementHistoryItemResponse>>> GetStockHistoryAsync(
        Guid productId,
        Guid warehouseId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// دریافت گزارش کالاهای کم‌موجود (Low Stock Report).
    /// </summary>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با لیستی از <see cref="LowStockItemResponse"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>Endpoint:</b> <c>GET /api/v1/inventory/reports/low-stock</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Report_View</c></para>
    /// <para><b>سناریو:</b> نمایش کالاهایی که موجودی فعلی‌شان از حداقل تعیین‌شده کمتر است.</para>
    /// <para><b>نکته:</b> لیست بر اساس دسترسی کاربر به انبارها فیلتر می‌شود.</para>
    /// </remarks>
    Task<ApiResult<List<LowStockItemResponse>>> GetLowStockReportAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// دریافت گزارش ارزش موجودی یک انبار (Inventory Valuation Report).
    /// </summary>
    /// <param name="warehouseId">شناسهٔ انبار مورد نظر.</param>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با <see cref="InventoryValuationResponse"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>Endpoint:</b> <c>GET /api/v1/inventory/reports/valuation?warehouseId={warehouseId}</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Report_View</c></para>
    /// <para><b>سناریو:</b> مشاهدهٔ ارزش ریالی/ارزی کل موجودی یک انبار بر اساس قیمت تمام‌شده.</para>
    /// <para><b>نکته:</b> کاربر باید به انبار موردنظر دسترسی خواندن داشته باشد.</para>
    /// </remarks>
    Task<ApiResult<InventoryValuationResponse>> GetInventoryValuationAsync(Guid warehouseId, CancellationToken cancellationToken = default);
}