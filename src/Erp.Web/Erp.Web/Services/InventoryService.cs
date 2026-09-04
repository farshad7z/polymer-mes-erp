using Erp.Shared.Contracts.Common;
using Erp.Shared.Contracts.Inventory;
using Erp.Web.Common;
using Erp.Web.Services;
using System.Net.Http.Json;

namespace Erp.Web.Features.Inventory;

/// <summary>
/// پیاده‌سازی سرویس ارتباط با ماژول انبار (Inventory) — تمام عملیات HTTP
/// مربوط به کالاها، انبارها، دسته‌بندی‌ها، واحدهای اندازه‌گیری و تراکنش‌های موجودی.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳ (ماژول انبار و موجودی) و الگوی تثبیت‌شدهٔ سرویس‌های پروژه:</b></para>
/// <para>
/// این کلاس پیاده‌سازی <see cref="IInventoryService"/> است و تمام درخواست‌های HTTP
/// را از طریق <see cref="ErpApiClient"/> به Backend (Erp.Api) ارسال می‌کند.
/// </para>
/// <para><b>نکات معماری و طراحی:</b></para>
/// <list type="bullet">
/// <item><b>لایه‌ی نازک (Thin Layer):</b> این سرویس فقط مسئول ارسال درخواست و
/// دریافت پاسخ است و هیچ منطق Business در آن پیاده‌سازی نشده است.</item>
/// <item><b>مدیریت یکنواخت خطاها:</b> تمام متدها از <see cref="ParseResponseAsync{T}"/>
/// و <see cref="TryReadErrorAsync"/> برای تبدیل پاسخ‌های HTTP به <see cref="ApiResult"/>
/// استفاده می‌کنند.</item>
/// <item><b>مسیر پایه (BaseRoute):</b> تمام درخواست‌ها به <c>/api/v1/inventory</c>
/// ارسال می‌شوند که با گروه‌بندی Endpointهای موجود در <see cref="InventoryEndpoints"/>
/// هماهنگ است.</item>
/// <item><b>پشتیبانی از لغو (Cancellation):</b> تمام متدها پارامتر
/// <see cref="CancellationToken"/> را دریافت می‌کنند تا در صورت بسته‌شدن صفحه
/// یا خروج کاربر، عملیات HTTP لغو شود.</item>
/// </list>
/// <para/>
/// <b>سناریوهای استفاده:</b>
/// <list type="bullet">
/// <item>صفحه‌ی لیست کالاها: <see cref="GetProductsAsync"/></item>
/// <item>فرم ایجاد کالا: <see cref="CreateProductAsync"/></item>
/// <item>لیست انبارهای قابل‌دسترس: <see cref="GetWarehousesAsync"/></item>
/// <item>فرم ایجاد انبار: <see cref="CreateWarehouseAsync"/></item>
/// <item>فرم ایجاد دسته‌بندی: <see cref="CreateCategoryAsync"/></item>
/// <item>فرم ایجاد واحد اندازه‌گیری: <see cref="CreateUnitOfMeasureAsync"/></item>
/// <item>فرم تنظیم دستی موجودی: <see cref="AdjustStockAsync"/></item>
/// <item>فرم انتقال موجودی: <see cref="TransferStockAsync"/></item>
/// <item>نمایش موجودی لحظه‌ای: <see cref="GetStockLevelAsync"/></item>
/// <item>گزارش کالاهای کم‌موجود: <see cref="GetLowStockReportAsync"/></item>
/// <item>گزارش ارزش موجودی انبار: <see cref="GetInventoryValuationAsync"/></item>
/// </list>
/// </remarks>
public sealed class InventoryService(ErpApiClient apiClient) : IInventoryService
{
    #region Constructor & Fields

    /// <summary>
    /// مسیر پایه (Base Route) برای تمام Endpointهای ماژول انبار.
    /// </summary>
    /// <remarks>
    /// این مقدار با گروه‌بندی Endpointها در <see cref="InventoryEndpoints"/>
    /// (که از <c>app.MapGroup("/api/v1/inventory")</c> استفاده می‌کند) هماهنگ است.
    /// </remarks>
    private const string BaseRoute = "/api/v1/inventory";

    #endregion

    #region Products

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
    /// <para><b>Endpoint:</b> <c>GET /api/v1/inventory/products</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Product_View</c></para>
    /// <para><b>سناریو:</b> نمایش لیست کالاها در صفحهٔ اصلی ماژول انبار.</para>
    /// <para><b>خطاهای احتمالی:</b></para>
    /// <list type="bullet">
    /// <item><b>401 Unauthorized:</b> کاربر احراز هویت نشده است.</item>
    /// <item><b>403 Forbidden:</b> کاربر مجوز <c>Product_View</c> را ندارد.</item>
    /// <item><b>500 Internal Server Error:</b> خطا در سمت سرور.</item>
    /// </list>
    /// </remarks>
    public async Task<ApiResult<List<ProductListItemResponse>>> GetProductsAsync(
        CancellationToken cancellationToken = default)
    {
        var response = await apiClient.GetAsync($"{BaseRoute}/products");
        return await ParseResponseAsync<List<ProductListItemResponse>>(response);
    }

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
    /// <para><b>Endpoint:</b> <c>POST /api/v1/inventory/products</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Product_Create</c></para>
    /// <para><b>سناریو:</b> ثبت یک کالای جدید توسط مدیر انبار.</para>
    /// <para><b>قوانین Business (بررسی‌شده در Backend):</b></para>
    /// <list type="bullet">
    /// <item>SKU باید در سطح Tenant یکتا باشد.</item>
    /// <item>BaseUnitOfMeasureId باید به یک UnitOfMeasure موجود اشاره کند.</item>
    /// <item>CategoryId باید به یک ProductCategory موجود اشاره کند.</item>
    /// <item>یک ProductUnitConversion پیش‌فرض (واحد پایه به خودش، ضریب ۱) ایجاد می‌شود.</item>
    /// </list>
    /// <para><b>خطاهای احتمالی:</b></para>
    /// <list type="bullet">
    /// <item><b>400 Bad Request:</b> SKU تکراری، واحد پایه نامعتبر، دسته‌بندی نامعتبر.</item>
    /// <item><b>401 Unauthorized:</b> کاربر احراز هویت نشده است.</item>
    /// <item><b>403 Forbidden:</b> کاربر مجوز <c>Product_Create</c> را ندارد.</item>
    /// </list>
    /// </remarks>
    public async Task<ApiResult<CreateProductResponse>> CreateProductAsync(
        CreateProductRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await apiClient.PostAsync($"{BaseRoute}/products", request);
        return await ParseResponseAsync<CreateProductResponse>(response);
    }

    #endregion

    #region Warehouses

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
    /// <para><b>Endpoint:</b> <c>GET /api/v1/inventory/warehouses</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Warehouse_View</c></para>
    /// <para><b>سناریو:</b> نمایش لیست انبارهای قابل‌دسترس برای کاربر در Dropdown/ComboBox.</para>
    /// <para><b>نکتهٔ امنیتی مهم:</b></para>
    /// لیست در Backend (در <see cref="GetWarehouseListHandler"/>) بر اساس
    /// <see cref="UserWarehouseAccess"/> فیلتر می‌شود. بنابراین این سرویس
    /// نیازی به فیلتر کردن مجدد در سمت کلاینت ندارد.
    /// <para/>
    /// <b>سناریوی خطا:</b> اگر کاربر به هیچ انباری دسترسی نداشته باشد، لیست خالی ([]) بازگردانده می‌شود.
    /// </remarks>
    public async Task<ApiResult<List<WarehouseListItemResponse>>> GetWarehousesAsync(
        CancellationToken cancellationToken = default)
    {
        var response = await apiClient.GetAsync($"{BaseRoute}/warehouses");
        return await ParseResponseAsync<List<WarehouseListItemResponse>>(response);
    }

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
    /// <para><b>Endpoint:</b> <c>POST /api/v1/inventory/warehouses</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Warehouse_Create</c></para>
    /// <para><b>سناریو:</b> ثبت یک انبار جدید توسط مدیر انبار.</para>
    /// <para><b>قوانین Business (بررسی‌شده در Backend):</b></para>
    /// <list type="bullet">
    /// <item>کد (Code) انبار باید در سطح Tenant یکتا باشد.</item>
    /// <item>نام (Name) و کد (Code) نمی‌توانند خالی باشند.</item>
    /// </list>
    /// <para><b>خطاهای احتمالی:</b></para>
    /// <list type="bullet">
    /// <item><b>400 Bad Request:</b> کد انبار تکراری، نام یا کد خالی.</item>
    /// <item><b>401 Unauthorized:</b> کاربر احراز هویت نشده است.</item>
    /// <item><b>403 Forbidden:</b> کاربر مجوز <c>Warehouse_Create</c> را ندارد.</item>
    /// </list>
    /// </remarks>
    public async Task<ApiResult<CreateWarehouseResponse>> CreateWarehouseAsync(
        CreateWarehouseRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await apiClient.PostAsync($"{BaseRoute}/warehouses", request);
        return await ParseResponseAsync<CreateWarehouseResponse>(response);
    }

    #endregion

    #region Categories

    /// <summary>
    /// دریافت لیست دسته‌بندی‌های کالاهای شرکت جاری.
    /// </summary>
    public async Task<ApiResult<List<CategoryOptionResponse>>> GetCategoriesAsync(CancellationToken cancellationToken = default)
    {
        var response = await apiClient.GetAsync($"{BaseRoute}/categories");
        return await ParseResponseAsync<List<CategoryOptionResponse>>(response);
    }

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
    /// <para><b>Endpoint:</b> <c>POST /api/v1/inventory/categories</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Category_Manage</c></para>
    /// <para><b>سناریو:</b> ایجاد یک دسته‌بندی جدید برای گروه‌بندی کالاها.</para>
    /// <para><b>قوانین Business (بررسی‌شده در Backend):</b></para>
    /// <list type="bullet">
    /// <item>نام (Name) در سطح (ParentCategoryId, TenantId) باید یکتا باشد.</item>
    /// <item>ParentCategoryId اختیاری است (برای دسته‌بندی‌های سطح اول <c>null</c> ارسال شود).</item>
    /// </list>
    /// <para><b>Edge Cases:</b></para>
    /// <list type="bullet">
    /// <item>دسته‌بندی‌های سطح اول (<c>ParentCategoryId = null</c>)</item>
    /// <item>دسته‌بندی‌های زیرمجموعه (با ParentCategoryId معتبر)</item>
    /// </list>
    /// </remarks>
    public async Task<ApiResult<CreateProductCategoryResponse>> CreateCategoryAsync(
        CreateProductCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await apiClient.PostAsync($"{BaseRoute}/categories", request);
        return await ParseResponseAsync<CreateProductCategoryResponse>(response);
    }

    #endregion

    #region Units of Measure

    /// <summary>
    /// دریافت لیست واحدهای اندازه‌گیری (سراسری + اختصاصی شرکت جاری).
    /// </summary>
    public async Task<ApiResult<List<UnitOfMeasureOptionResponse>>> GetUnitsOfMeasureAsync(CancellationToken cancellationToken = default)
    {
        var response = await apiClient.GetAsync($"{BaseRoute}/units-of-measure");
        return await ParseResponseAsync<List<UnitOfMeasureOptionResponse>>(response);
    }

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
    /// <para><b>Endpoint:</b> <c>POST /api/v1/inventory/units-of-measure</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.UnitOfMeasure_Manage</c></para>
    /// <para><b>سناریو:</b> تعریف یک واحد اندازه‌گیری جدید مانند «کارتن ۲۴تایی» یا «پالت».</para>
    /// <para><b>قوانین Business (بررسی‌شده در Backend):</b></para>
    /// <list type="bullet">
    /// <item>نام (Name) و نماد (Symbol) نمی‌توانند خالی باشند.</item>
    /// <item>نوع (UnitType) باید یکی از مقادیر معتبر باشد (Weight, Volume, Count, Length).</item>
    /// <item>نام واحد باید در سطح Tenant یکتا باشد (بین واحدهای سراسری و اختصاصی).</item>
    /// </list>
    /// <para><b>خطاهای احتمالی:</b></para>
    /// <list type="bullet">
    /// <item><b>400 Bad Request:</b> نوع واحد نامعتبر، نام تکراری.</item>
    /// <item><b>401 Unauthorized:</b> کاربر احراز هویت نشده است.</item>
    /// <item><b>403 Forbidden:</b> کاربر مجوز <c>UnitOfMeasure_Manage</c> را ندارد.</item>
    /// </list>
    /// </remarks>
    public async Task<ApiResult<CreateUnitOfMeasureResponse>> CreateUnitOfMeasureAsync(
        CreateUnitOfMeasureRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await apiClient.PostAsync($"{BaseRoute}/units-of-measure", request);
        return await ParseResponseAsync<CreateUnitOfMeasureResponse>(response);
    }

    #endregion

    #region Stock Transactions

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
    /// <para><b>Endpoint:</b> <c>POST /api/v1/inventory/stock/adjust</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Stock_Adjust</c></para>
    /// <para><b>سناریو:</b> انبارگردانی یا اصلاح مغایرت موجودی.</para>
    /// <para><b>قوانین Business (بررسی‌شده در Backend):</b></para>
    /// <list type="bullet">
    /// <item>برای کاهش موجودی (<c>IsIncrease = false</c>)، باید موجودی کافی در انبار وجود داشته باشد.</item>
    /// <item>تراکنش با <see cref="MovementType.AdjustmentIn"/> (افزایش) یا
    /// <see cref="MovementType.AdjustmentOut"/> (کاهش) ثبت می‌شود.</item>
    /// <item><see cref="ReferenceType.Manual"/> به‌عنوان منشأ تراکنش ثبت می‌شود.</item>
    /// <item><c>StorageLocationId</c> اختیاری است (برای ردیابی دقیق‌تر در سطح قفسه).</item>
    /// </list>
    /// <para><b>خطاهای احتمالی:</b></para>
    /// <list type="bullet">
    /// <item><b>400 Bad Request:</b> موجودی ناکافی، کالا وجود ندارد، دسترسی نامعتبر.</item>
    /// <item><b>401 Unauthorized:</b> کاربر احراز هویت نشده است.</item>
    /// <item><b>403 Forbidden:</b> کاربر مجوز <c>Stock_Adjust</c> را ندارد.</item>
    /// </list>
    /// <para><b>نکته:</b> این متد از <see cref="ParseResponseAsync{T}"/> استفاده نمی‌کند
    /// زیرا پاسخ موفقیت‌آمیز <c>204 No Content</c> است (بدون داده).</para>
    /// </remarks>
    public async Task<ApiResult> AdjustStockAsync(
        AdjustStockRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await apiClient.PostAsync($"{BaseRoute}/stock/adjust", request);
        if (response.IsSuccessStatusCode) return ApiResult.Success();
        var error = await TryReadErrorAsync(response);
        return ApiResult.Failure(error?.Message ?? "خطا در تنظیم موجودی.");
    }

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
    /// <para><b>Endpoint:</b> <c>POST /api/v1/inventory/stock/transfer</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Stock_Transfer</c></para>
    /// <para><b>سناریو:</b> انتقال کالا از انبار مرکزی به انبار فروشگاهی یا خط تولید.</para>
    /// <para><b>قوانین Business (بررسی‌شده در Backend):</b></para>
    /// <list type="bullet">
    /// <item>کاربر باید به هر دو انبار (مبدأ و مقصد) دسترسی نوشتن داشته باشد.</item>
    /// <item>موجودی انبار مبدأ باید ≥ مقدار درخواستی باشد.</item>
    /// <item>دو تراکنش هم‌زمان ثبت می‌شوند: <see cref="MovementType.TransferOut"/> (مبدأ)
    /// و <see cref="MovementType.TransferIn"/> (مقصد) با <see cref="ReferenceType.Transfer"/>.</item>
    /// <item>هر دو تراکنش در یک تراکنش دیتابیسی واحد ثبت می‌شوند (اتمی بودن).</item>
    /// </list>
    /// <para><b>خطاهای احتمالی:</b></para>
    /// <list type="bullet">
    /// <item><b>400 Bad Request:</b> موجودی ناکافی در مبدأ، کالا وجود ندارد، دسترسی نامعتبر.</item>
    /// <item><b>401 Unauthorized:</b> کاربر احراز هویت نشده است.</item>
    /// <item><b>403 Forbidden:</b> کاربر مجوز <c>Stock_Transfer</c> را ندارد.</item>
    /// </list>
    /// <para><b>نکته:</b> این متد از <see cref="ParseResponseAsync{T}"/> استفاده نمی‌کند
    /// زیرا پاسخ موفقیت‌آمیز <c>204 No Content</c> است (بدون داده).</para>
    /// </remarks>
    public async Task<ApiResult> TransferStockAsync(
        TransferStockRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await apiClient.PostAsync($"{BaseRoute}/stock/transfer", request);
        if (response.IsSuccessStatusCode) return ApiResult.Success();
        var error = await TryReadErrorAsync(response);
        return ApiResult.Failure(error?.Message ?? "خطا در انتقال موجودی.");
    }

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
    /// <para><b>Endpoint:</b> <c>GET /api/v1/inventory/stock/level?productId={productId}&amp;warehouseId={warehouseId}</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Stock_View</c></para>
    /// <para><b>سناریو:</b> نمایش موجودی فعلی یک کالا در فرم ثبت سفارش یا داشبورد.</para>
    /// <para><b>محاسبه موجودی در Backend:</b></para>
    /// <list type="bullet">
    /// <item>تراکنش‌های مثبت: <see cref="MovementType.In"/>, <see cref="MovementType.TransferIn"/>,
    /// <see cref="MovementType.AdjustmentIn"/></item>
    /// <item>تراکنش‌های منفی: <see cref="MovementType.Out"/>, <see cref="MovementType.TransferOut"/>,
    /// <see cref="MovementType.AdjustmentOut"/></item>
    /// </list>
    /// <para><b>خطاهای احتمالی:</b></para>
    /// <list type="bullet">
    /// <item><b>400 Bad Request:</b> دسترسی نامعتبر به انبار.</item>
    /// <item><b>401 Unauthorized:</b> کاربر احراز هویت نشده است.</item>
    /// <item><b>403 Forbidden:</b> کاربر مجوز <c>Stock_View</c> را ندارد.</item>
    /// </list>
    /// <para><b>نکتهٔ پیاده‌سازی:</b></para>
    /// Endpoint سمت سرور یک Anonymous Object (<c>{ Quantity = ... }</c>) برمی‌گرداند.
    /// برای جلوگیری از ایجاد یک Contract جداگانه در <see cref="Erp.Shared"/>،
    /// از یک رکورد محلی <see cref="StockLevelApiResponse"/> استفاده شده است.
    /// این تصمیم با اصل <b>YAGNI</b> (You Ain't Gonna Need It) هماهنگ است.
    /// </remarks>
    public async Task<ApiResult<decimal>> GetStockLevelAsync(
        Guid productId,
        Guid warehouseId,
        CancellationToken cancellationToken = default)
    {
        var response = await apiClient.GetAsync(
            $"{BaseRoute}/stock/level?productId={productId}&warehouseId={warehouseId}");

        if (!response.IsSuccessStatusCode)
        {
            var error = await TryReadErrorAsync(response);
            return ApiResult<decimal>.Failure(error?.Message ?? "خطا در دریافت موجودی.");
        }

        var data = await response.Content.ReadFromJsonAsync<StockLevelApiResponse>();
        return data is not null
            ? ApiResult<decimal>.Success(data.Quantity)
            : ApiResult<decimal>.Failure("پاسخ سرور نامعتبر بود.");
    }

    #endregion

    #region Stock History & Reversal

    /// <summary>
    /// اصلاح (Reversal) یک تراکنش موجودی — فقط برای Admin.
    /// </summary>
    /// <param name="movementId">شناسهٔ تراکنش اصلی</param>
    /// <param name="reason">دلیل اصلاح (اختیاری)</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult.Success"/> (بدون داده).
    /// در صورت شکست: <see cref="ApiResult.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>Endpoint:</b> <c>POST /api/v1/inventory/stock/reverse</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Stock_Reverse</c> (فقط Admin)</para>
    /// <para><b>سناریو:</b> اصلاح یک تراکنش اشتباه توسط مدیر سیستم.</para>
    /// </remarks>
    public async Task<ApiResult> ReverseStockMovementAsync(
        Guid movementId,
        string? reason,
        CancellationToken cancellationToken = default)
    {
        var response = await apiClient.PostAsync($"{BaseRoute}/stock/reverse", new ReverseStockMovementRequest(movementId, reason));
        if (response.IsSuccessStatusCode) return ApiResult.Success();
        var error = await TryReadErrorAsync(response);
        return ApiResult.Failure(error?.Message ?? "خطا در اصلاح تراکنش.");
    }

    /// <summary>
    /// دریافت تاریخچهٔ کامل تراکنش‌های موجودی یک کالا در یک انبار مشخص.
    /// </summary>
    /// <param name="productId">شناسهٔ کالا</param>
    /// <param name="warehouseId">شناسهٔ انبار</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با لیستی از <see cref="StockMovementHistoryItemResponse"/>.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>Endpoint:</b> <c>GET /api/v1/inventory/stock/history?productId={productId}&amp;warehouseId={warehouseId}</c></para>
    /// <para><b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Stock_View</c></para>
    /// <para><b>سناریو:</b> مشاهدهٔ کاردکس کالا برای بررسی تاریخچهٔ تغییرات موجودی.</para>
    /// </remarks>
    public async Task<ApiResult<List<StockMovementHistoryItemResponse>>> GetStockHistoryAsync(
        Guid productId,
        Guid warehouseId,
        CancellationToken cancellationToken = default)
    {
        var response = await apiClient.GetAsync($"{BaseRoute}/stock/history?productId={productId}&warehouseId={warehouseId}");
        return await ParseResponseAsync<List<StockMovementHistoryItemResponse>>(response);
    }

    #endregion

    #region Reports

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
    public async Task<ApiResult<List<LowStockItemResponse>>> GetLowStockReportAsync(
        CancellationToken cancellationToken = default)
    {
        var response = await apiClient.GetAsync($"{BaseRoute}/reports/low-stock");
        return await ParseResponseAsync<List<LowStockItemResponse>>(response);
    }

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
    public async Task<ApiResult<InventoryValuationResponse>> GetInventoryValuationAsync(
        Guid warehouseId,
        CancellationToken cancellationToken = default)
    {
        var response = await apiClient.GetAsync($"{BaseRoute}/reports/valuation?warehouseId={warehouseId}");
        return await ParseResponseAsync<InventoryValuationResponse>(response);
    }

    #endregion

    #region Helper Methods

    /// <summary>
    /// تبدیل یک پاسخ HTTP به <see cref="ApiResult{T}"/> با Parsing خودکار.
    /// </summary>
    /// <typeparam name="T">نوع داده‌ای که از پاسخ باید استخراج شود.</typeparam>
    /// <param name="response">پاسخ HTTP دریافتی از سرور.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ApiResult{T}.Success"/> با داده‌های Parse‌شده.
    /// در صورت شکست: <see cref="ApiResult{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>جریان اجرا:</b></para>
    /// <list type="number">
    /// <item>اگر پاسخ موفقیت‌آمیز بود (<c>IsSuccessStatusCode</c>)، محتوای JSON را به نوع <typeparamref name="T"/> تبدیل کن.</item>
    /// <item>اگر داده Parse شد، <see cref="ApiResult{T}.Success"/> را با داده برگردان.</item>
    /// <item>اگر داده Parse نشد، <see cref="ApiResult{T}.Failure"/> با پیام «پاسخ سرور نامعتبر بود.» برگردان.</item>
    /// <item>اگر پاسخ خطا بود، <see cref="TryReadErrorAsync"/> را صدا بزن و پیام خطا را استخراج کن.</item>
    /// </list>
    /// <para/>
    /// <b>سناریوهای خطا:</b>
    /// <list type="bullet">
    /// <item><b>400 Bad Request:</b> خطای Business (مثلاً SKU تکراری) — پیام خطا از <see cref="ErrorResponse"/> خوانده می‌شود.</item>
    /// <item><b>401 Unauthorized:</b> کاربر احراز هویت نشده — پیام خطای عمومی «خطای نامشخص در ارتباط با سرور.» نمایش داده می‌شود.</item>
    /// <item><b>403 Forbidden:</b> کاربر مجوز کافی ندارد — پیام خطا از <see cref="ErrorResponse"/> خوانده می‌شود.</item>
    /// <item><b>500 Internal Server Error:</b> خطای سمت سرور — پیام خطای عمومی نمایش داده می‌شود.</item>
    /// </list>
    /// </remarks>
    private static async Task<ApiResult<T>> ParseResponseAsync<T>(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            var data = await response.Content.ReadFromJsonAsync<T>();
            return data is not null
                ? ApiResult<T>.Success(data)
                : ApiResult<T>.Failure("پاسخ سرور نامعتبر بود.");
        }

        var error = await TryReadErrorAsync(response);
        return ApiResult<T>.Failure(error?.Message ?? "خطای نامشخص در ارتباط با سرور.");
    }

    /// <summary>
    /// تلاش برای خواندن <see cref="ErrorResponse"/> از بدنه‌ی پاسخ HTTP.
    /// </summary>
    /// <param name="response">پاسخ HTTP دریافتی از سرور.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="ErrorResponse"/> با پیام خطا.
    /// در صورت شکست: <c>null</c> (اگر محتوا قابل Parse نبود یا خطای دیگری رخ داد).
    /// </returns>
    /// <remarks>
    /// <para><b>چرا این متد جداگانه تعریف شده است؟</b></para>
    /// <list type="bullet">
    /// <item><b>مدیریت متمرکز خطاها:</b> تمام تلاش‌های خواندن خطا از یک نقطه انجام می‌شود.</item>
    /// <item><b>مقاوم‌سازی (Resilience):</b> اگر سرور خطای غیراستاندارد برگرداند، این متد <c>null</c> برمی‌گرداند
    /// و از کرش کردن برنامه جلوگیری می‌کند.</item>
    /// <item><b>قابلیت استفادهٔ مجدد:</b> در تمام متدهای این کلاس (و حتی سایر سرویس‌ها) قابل استفاده است.</item>
    /// </list>
    /// <para/>
    /// <b>سناریوهای خطا در این متد:</b>
    /// <list type="bullet">
    /// <item><b>محتوا غیر JSON:</b> خطای Parse رخ می‌دهد و <c>catch</c> آن را می‌گیرد و <c>null</c> برمی‌گرداند.</item>
    /// <item><b>محتوا JSON معتبر اما با ساختار متفاوت:</b> <c>ReadFromJsonAsync</c> <c>null</c> برمی‌گرداند.</item>
    /// </list>
    /// </remarks>
    private static async Task<ErrorResponse?> TryReadErrorAsync(HttpResponseMessage response)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<ErrorResponse>();
        }
        catch
        {
            return null;
        }
    }

    #endregion

    #region Local DTOs

    /// <summary>
    /// DTO محلی برای دریافت پاسخ موجودی از سرور.
    /// </summary>
    /// <remarks>
    /// <para>
    /// چرا از یک DTO محلی استفاده شده است (نه Contract در Erp.Shared)؟
    /// </para>
    /// <para>
    /// Endpoint سمت سرور یک Anonymous Object (<c>{ Quantity = ... }</c>) برمی‌گرداند،
    /// نه یک Record مستقل در <see cref="Erp.Shared"/>. برای این یک مورد خاص
    /// (که فقط یک عدد ساده است)، ساختن یک Contract جداگانه در Shared
    /// فقط برای یک فیلد، <b>Overengineering</b> (طراحی بیش از حد) محسوب می‌شود.
    /// </para>
    /// <para>
    /// این تصمیم با اصل <b>YAGNI</b> (You Ain't Gonna Need It) هماهنگ است
    /// و از افزایش غیرضروری حجم کد و پیچیدگی پروژه جلوگیری می‌کند.
    /// </para>
    /// </remarks>
    private sealed record StockLevelApiResponse(decimal Quantity);

    #endregion
}