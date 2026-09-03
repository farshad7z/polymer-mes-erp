using Erp.Shared.Contracts.Inventory;
using Erp.Web.Common;

namespace Erp.Web.Features.Inventory;

/// <summary>
/// سرویس ارتباط با ماژول انبار (Inventory) — مسئول تمام عملیات HTTP مربوط به
/// کالاها، انبارها، دسته‌بندی‌ها، واحدهای اندازه‌گیری و تراکنش‌های موجودی.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳ (ماژول انبار و موجودی) و الگوی تثبیت‌شدهٔ سرویس‌های پروژه:</b></para>
/// <para>
/// این اینترفیس دقیقاً مطابق با الگوی <see cref="IRoleService"/>، <see cref="IUserService"/>
/// و <see cref="ILicensingService"/> طراحی شده است و تمام عملیات مربوط به ماژول انبار
/// را از طریق HTTP به <see cref="ErpApiClient"/> ارسال می‌کند.
/// </para>
/// <para><b>نکتهٔ معماری:</b></para>
/// <list type="bullet">
/// <item>تمام متدها از <see cref="ApiResult{T}"/> یا <see cref="ApiResult"/> برای
/// بازگرداندن پاسخ استفاده می‌کنند تا مدیریت خطاها و نمایش پیام‌های کاربری یکنواخت باشد.</item>
/// <item>پارامتر <see cref="CancellationToken"/> در تمام متدها برای پشتیبانی از لغو
/// عملیات (مثلاً هنگام بسته‌شدن صفحه) در نظر گرفته شده است.</item>
/// <item>این سرویس در لایهٔ <b>Presentation (Blazor)</b> قرار دارد و تنها مسئول
/// ارسال درخواست‌های HTTP است — هیچ منطق Business در آن پیاده‌سازی نمی‌شود.</item>
/// </list>
/// </remarks>
public interface IInventoryService
{
    // ================================================================
    // مدیریت کالاها (Products)
    // ================================================================

    /// <summary>
    /// دریافت لیست تمام کالاهای شرکت جاری.
    /// </summary>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با لیستی از
    /// <see cref="ProductListItemResponse"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <b>Endpoint:</b> <c>GET /api/v1/inventory/products</c>
    /// <para/>
    /// <b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Product_View</c>
    /// </remarks>
    Task<ApiResult<List<ProductListItemResponse>>> GetProductsAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// ایجاد یک کالای جدید در سیستم.
    /// </summary>
    /// <param name="request">داده‌های کالای جدید (SKU، نام، قیمت، ...)</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با <see cref="CreateProductResponse"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <b>Endpoint:</b> <c>POST /api/v1/inventory/products</c>
    /// <para/>
    /// <b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Product_Create</c>
    /// <para/>
    /// <b>قوانین Business:</b>
    /// <list type="bullet">
    /// <item>SKU باید در سطح Tenant یکتا باشد.</item>
    /// <item>BaseUnitOfMeasureId باید به یک UnitOfMeasure موجود اشاره کند.</item>
    /// <item>CategoryId باید به یک ProductCategory موجود اشاره کند.</item>
    /// <item>یک ProductUnitConversion پیش‌فرض (واحد پایه به خودش، ضریب ۱)
    /// به‌طور خودکار ایجاد می‌شود.</item>
    /// </list>
    /// </remarks>
    Task<ApiResult<CreateProductResponse>> CreateProductAsync(
        CreateProductRequest request,
        CancellationToken cancellationToken = default);

    // ================================================================
    // مدیریت انبارها (Warehouses)
    // ================================================================

    /// <summary>
    /// دریافت لیست انبارهایی که کاربر جاری به آن‌ها دسترسی دارد.
    /// </summary>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با لیستی از
    /// <see cref="WarehouseListItemResponse"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <b>Endpoint:</b> <c>GET /api/v1/inventory/warehouses</c>
    /// <para/>
    /// <b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Warehouse_View</c>
    /// <para/>
    /// <b>نکتهٔ امنیتی:</b> لیست بر اساس <see cref="UserWarehouseAccess"/> در Backend
    /// فیلتر می‌شود و فقط انبارهای قابل‌دسترس برای کاربر بازگردانده می‌شوند.
    /// </remarks>
    Task<ApiResult<List<WarehouseListItemResponse>>> GetWarehousesAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// ایجاد یک انبار جدید در سیستم.
    /// </summary>
    /// <param name="request">داده‌های انبار جدید (نام، کد، آدرس، وضعیت پیش‌فرض)</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با <see cref="CreateWarehouseResponse"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <b>Endpoint:</b> <c>POST /api/v1/inventory/warehouses</c>
    /// <para/>
    /// <b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Warehouse_Create</c>
    /// <para/>
    /// <b>قوانین Business:</b>
    /// <list type="bullet">
    /// <item>کد (Code) انبار باید در سطح Tenant یکتا باشد.</item>
    /// <item>نام (Name) و کد (Code) نمی‌توانند خالی باشند.</item>
    /// </list>
    /// </remarks>
    Task<ApiResult<CreateWarehouseResponse>> CreateWarehouseAsync(
        CreateWarehouseRequest request,
        CancellationToken cancellationToken = default);

    // ================================================================
    // مدیریت دسته‌بندی کالاها (Product Categories)
    // ================================================================

    /// <summary>
    /// ایجاد یک دسته‌بندی جدید برای کالاها (ساختار درختی).
    /// </summary>
    /// <param name="request">داده‌های دسته‌بندی جدید (نام، والد اختیاری)</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با <see cref="CreateProductCategoryResponse"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <b>Endpoint:</b> <c>POST /api/v1/inventory/categories</c>
    /// <para/>
    /// <b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Category_Manage</c>
    /// <para/>
    /// <b>قوانین Business:</b>
    /// <list type="bullet">
    /// <item>نام (Name) در سطح (ParentCategoryId, TenantId) باید یکتا باشد.</item>
    /// <item>ParentCategoryId اختیاری است (برای دسته‌بندی‌های سطح اول null ارسال شود).</item>
    /// </list>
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
    /// <para><b>نکتهٔ امنیتی:</b> دسته‌بندی‌ها داده‌های مرجع کم‌حساسیتی هستند و
    /// هر کاربر لاگین‌شده باید بتواند آن‌ها را ببیند.</para>
    /// </remarks>
    Task<ApiResult<List<CategoryOptionResponse>>> GetCategoriesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// دریافت لیست واحدهای اندازه‌گیری (سراسری + اختصاصی شرکت جاری) — برای پر کردن Dropdown/ComboBox.
    /// </summary>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با لیستی از <see cref="UnitOfMeasureOptionResponse"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>Endpoint:</b> <c>GET /api/v1/inventory/units-of-measure</c></para>
    /// <para><b>مجوز موردنیاز:</b> فقط احراز هویت (بدون Permission خاص) — طبق تصمیم معماری.</para>
    /// <para><b>سناریو:</b> پر کردن Dropdown انتخاب واحد پایه در فرم ایجاد/ویرایش کالا.</para>
    /// <para><b>نکتهٔ فنی:</b> این لیست شامل هر دو نوع واحد است:
    /// <list type="bullet">
    /// <item>واحدهای سراسری (مانند «کیلوگرم»، «متر»، «عدد»)</item>
    /// <item>واحدهای اختصاصی شرکت جاری (مانند «کارتن ۲۴تایی»)</item>
    /// </list>
    /// </para>
    /// </remarks>
    Task<ApiResult<List<UnitOfMeasureOptionResponse>>> GetUnitsOfMeasureAsync(CancellationToken cancellationToken = default);

    // ================================================================
    // مدیریت واحدهای اندازه‌گیری (Units of Measure)
    // ================================================================

    /// <summary>
    /// ایجاد یک واحد اندازه‌گیری جدید (اختصاصی شرکت).
    /// </summary>
    /// <param name="request">داده‌های واحد جدید (نام، نماد، نوع)</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با <see cref="CreateUnitOfMeasureResponse"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <b>Endpoint:</b> <c>POST /api/v1/inventory/units-of-measure</c>
    /// <para/>
    /// <b>مجوز موردنیاز:</b> <c>Permissions.Inventory.UnitOfMeasure_Manage</c>
    /// <para/>
    /// <b>قوانین Business:</b>
    /// <list type="bullet">
    /// <item>نام (Name) و نماد (Symbol) نمی‌توانند خالی باشند.</item>
    /// <item>نوع (UnitType) باید یکی از مقادیر معتبر باشد (Weight, Volume, Count, Length).</item>
    /// <item>نام واحد باید در سطح Tenant یکتا باشد (بین واحدهای سراسری و اختصاصی).</item>
    /// </list>
    /// </remarks>
    Task<ApiResult<CreateUnitOfMeasureResponse>> CreateUnitOfMeasureAsync(
        CreateUnitOfMeasureRequest request,
        CancellationToken cancellationToken = default);

    // ================================================================
    // تراکنش‌های موجودی (Stock Transactions)
    // ================================================================

    /// <summary>
    /// تنظیم دستی موجودی یک کالا در یک انبار مشخص (افزایش یا کاهش).
    /// </summary>
    /// <param name="request">داده‌های تنظیم موجودی (محصول، انبار، مقدار، جهت، توضیح)</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult.Success"/> (بدون داده).
    /// در صورت شکست: <see cref="ApiResult.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <b>Endpoint:</b> <c>POST /api/v1/inventory/stock/adjust</c>
    /// <para/>
    /// <b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Stock_Adjust</c>
    /// <para/>
    /// <b>قوانین Business (طبق سند ۳، بخش ۷.۲):</b>
    /// <list type="bullet">
    /// <item>برای کاهش موجودی (IsIncrease = false)، باید موجودی کافی در انبار وجود داشته باشد.</item>
    /// <item>تراکنش با <see cref="MovementType.AdjustmentIn"/> (افزایش) یا
    /// <see cref="MovementType.AdjustmentOut"/> (کاهش) ثبت می‌شود.</item>
    /// <item><see cref="ReferenceType.Manual"/> به‌عنوان منشأ تراکنش ثبت می‌شود.</item>
    /// <item><c>StorageLocationId</c> اختیاری است (برای ردیابی دقیق‌تر در سطح قفسه).</item>
    /// </list>
    /// </remarks>
    Task<ApiResult> AdjustStockAsync(
        AdjustStockRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// انتقال موجودی یک کالا از یک انبار به انبار دیگر.
    /// </summary>
    /// <param name="request">داده‌های انتقال (محصول، انبار مبدأ، انبار مقصد، مقدار، توضیح)</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult.Success"/> (بدون داده).
    /// در صورت شکست: <see cref="ApiResult.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <b>Endpoint:</b> <c>POST /api/v1/inventory/stock/transfer</c>
    /// <para/>
    /// <b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Stock_Transfer</c>
    /// <para/>
    /// <b>قوانین Business (طبق سند ۳، بخش ۷.۵):</b>
    /// <list type="bullet">
    /// <item>کاربر باید به هر دو انبار (مبدأ و مقصد) دسترسی نوشتن داشته باشد.</item>
    /// <item>موجودی انبار مبدأ باید ≥ مقدار درخواستی باشد.</item>
    /// <item>دو تراکنش هم‌زمان ثبت می‌شوند: <see cref="MovementType.TransferOut"/> (مبدأ)
    /// و <see cref="MovementType.TransferIn"/> (مقصد) با <see cref="ReferenceType.Transfer"/>.</item>
    /// <item>هر دو تراکنش در یک تراکنش دیتابیسی واحد ثبت می‌شوند (اتمی بودن).</item>
    /// </list>
    /// </remarks>
    Task<ApiResult> TransferStockAsync(
        TransferStockRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// دریافت موجودی لحظه‌ای یک کالا در یک انبار مشخص.
    /// </summary>
    /// <param name="productId">شناسهٔ کالا</param>
    /// <param name="warehouseId">شناسهٔ انبار</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با موجودی فعلی به‌صورت <see cref="decimal"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <b>Endpoint:</b> <c>GET /api/v1/inventory/stock/level?productId={productId}&amp;warehouseId={warehouseId}</c>
    /// <para/>
    /// <b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Stock_View</c>
    /// <para/>
    /// <b>محاسبه موجودی:</b>
    /// <list type="bullet">
    /// <item>تراکنش‌های مثبت: <see cref="MovementType.In"/>, <see cref="MovementType.TransferIn"/>,
    /// <see cref="MovementType.AdjustmentIn"/></item>
    /// <item>تراکنش‌های منفی: <see cref="MovementType.Out"/>, <see cref="MovementType.TransferOut"/>,
    /// <see cref="MovementType.AdjustmentOut"/></item>
    /// </list>
    /// </remarks>
    Task<ApiResult<decimal>> GetStockLevelAsync(
        Guid productId,
        Guid warehouseId,
        CancellationToken cancellationToken = default);
 
}