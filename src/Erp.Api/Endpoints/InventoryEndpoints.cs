using Erp.Application.Features.Inventory.ProductCategories.CreateProductCategory;
using Erp.Application.Features.Inventory.ProductCategories.GetCategoryList;
using Erp.Application.Features.Inventory.Products.CreateProduct;
using Erp.Application.Features.Inventory.Products.GetProductList;
using Erp.Application.Features.Inventory.Reports.GetInventoryValuation;
using Erp.Application.Features.Inventory.Reports.GetLowStockProducts;
using Erp.Application.Features.Inventory.Stock.AdjustStock;
using Erp.Application.Features.Inventory.Stock.GetStockLevel;
using Erp.Application.Features.Inventory.Stock.GetStockMovementHistory;
using Erp.Application.Features.Inventory.Stock.ReverseStockMovement;
using Erp.Application.Features.Inventory.Stock.ReverseTransfer; // ← اضافه شد
using Erp.Application.Features.Inventory.Stock.TransferStock;
using Erp.Application.Features.Inventory.UnitsOfMeasure.CreateUnitOfMeasure;
using Erp.Application.Features.Inventory.UnitsOfMeasure.GetUnitOfMeasureList;
using Erp.Application.Features.Inventory.Warehouses.CreateWarehouse;
using Erp.Application.Features.Inventory.Warehouses.GetWarehouseList;
using Erp.Domain.Entities.Inventory;
using Erp.Shared.Constants;
using Erp.Shared.Contracts.Common;
using MediatR;

// ================================================================
// Alias برای رفع ابهام بین Application Responses و Contracts Responses
// ================================================================
using Contract = Erp.Shared.Contracts.Inventory;

namespace Erp.Api.Endpoints;

/// <summary>
/// مجموعه اندپوینت‌های ماژول انبار (Inventory) — طبق سند ۳ (ماژول انبار و موجودی).
/// </summary>
/// <remarks>
/// <para><b>معماری لایهٔ نازک (Thin Layer):</b></para>
/// این کلاس صرفاً مسئول <b>مسیریابی (Routing)</b> و <b>نگاشت درخواست/پاسخ</b> است.
/// هیچ منطق کسب‌وکاری در این لایه پیاده‌سازی نشده است. تمام عملیات‌ها از طریق
/// <see cref="ISender"/> به <c>Command</c>/<c>Query</c>های مربوطه در لایهٔ
/// <see cref="Erp.Application"/> ارسال شده و نتیجهٔ حاصل از <see cref="Result"/>
/// یا <see cref="Result{T}"/> به کد وضعیت HTTP مناسب نگاشت می‌شود.
/// <para/>
/// <b>ساختار گروه‌بندی:</b>
/// تمام اندپوینت‌ها زیر یک گروه اصلی <c>/api/v1/inventory</c> قرار گرفته‌اند.
/// زیرمسیرهای جدا (مانند <c>/products</c>، <c>/warehouses</c>، <c>/stock</c>، <c>/reports</c>)
/// تفکیک منطقی را بدون نیاز به چند فایل Endpoint جدا فراهم می‌کنند.
/// <para/>
/// <b>رفع ابهام (Ambiguity Resolution):</b>
/// در این فایل از <c>Contract</c> به‌عنوان alias برای <see cref="Erp.Shared.Contracts.Inventory"/>
/// استفاده شده است تا از تداخل نام‌ها با <c>Response</c>های مشابه در لایهٔ
/// <see cref="Erp.Application"/> جلوگیری شود.
/// <para/>
/// <b>مجوزها (Authorization) - مطابق با سند ۳، بخش ۸.۲ و ۸.۳:</b>
/// تمام اندپوینت‌ها با مجوزهای گرانولار (جزئی) محافظت شده‌اند تا ماتریس دسترسی
/// نقش‌های مختلف (Clerk, Operator, Manager, Admin) به‌درستی پیاده‌سازی شود.
/// </remarks>
public static class InventoryEndpoints
{
    /// <summary>
    /// ثبت تمام اندپوینت‌های ماژول انبار در مسیریاب (Router).
    /// </summary>
    /// <param name="app">نمونهٔ <see cref="IEndpointRouteBuilder"/> برای افزودن مسیرها</param>
    public static void MapInventoryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/inventory")
                       .WithTags("Inventory");

        MapUnitOfMeasureEndpoints(group);
        MapProductCategoryEndpoints(group);
        MapWarehouseEndpoints(group);
        MapProductEndpoints(group);
        MapStockEndpoints(group);
        MapReportEndpoints(group);
    }

    #region واحدهای اندازه‌گیری (Units of Measure)

    /// <summary>
    /// ثبت اندپوینت‌های مربوط به واحدهای اندازه‌گیری.
    /// </summary>
    private static void MapUnitOfMeasureEndpoints(IEndpointRouteBuilder group)
    {
        // ================================================================
        // ایجاد واحد اندازه‌گیری (POST)
        // ================================================================
        group.MapPost("/units-of-measure", async (
            Contract.CreateUnitOfMeasureRequest request,
            ISender sender,
            CancellationToken ct) =>
        {
            if (!Enum.TryParse<UnitType>(request.UnitType, ignoreCase: true, out var unitType))
                return Results.BadRequest(new ErrorResponse(
                    "INVALID_UNIT_TYPE",
                    "نوع واحد نامعتبر است. مقادیر معتبر: Weight, Volume, Count, Length"));

            var command = new CreateUnitOfMeasureCommand(request.Name, request.Symbol, unitType);
            var result = await sender.Send(command, ct);

            if (!result.IsSuccess)
                return Results.BadRequest(new ErrorResponse(
                    "UOM_CREATE_FAILED",
                    result.ErrorMessage!));

            var response = new Contract.CreateUnitOfMeasureResponse(result.Value!.Id, result.Value.Name);
            return Results.Created($"/api/v1/inventory/units-of-measure/{response.Id}", response);
        })
        .RequireAuthorization(Permissions.Inventory.UnitOfMeasure_Manage)
        .WithName("CreateUnitOfMeasure")
        .WithSummary("ایجاد واحد اندازه‌گیری")
        .WithDescription("یک واحد اندازه‌گیری جدید (اختصاصی شرکت) ایجاد می‌کند.");

        // ================================================================
        // دریافت لیست واحدهای اندازه‌گیری (GET) — داده‌ی مرجع کم‌حساسیت
        // ================================================================
        group.MapGet("/units-of-measure", async (
            ISender sender,
            CancellationToken ct) =>
        {
            var result = await sender.Send(new GetUnitOfMeasureListQuery(), ct);
            return Results.Ok(result.Value);
        })
        .RequireAuthorization() // فقط احراز هویت، بدون Permission خاص
        .WithName("GetUnitOfMeasureList")
        .WithSummary("دریافت لیست واحدهای اندازه‌گیری")
        .WithDescription("لیست واحدهای اندازه‌گیری (سراسری + اختصاصی شرکت جاری) را بازمی‌گرداند.");
    }

    #endregion

    #region دسته‌بندی کالاها (Product Categories)

    /// <summary>
    /// ثبت اندپوینت‌های مربوط به دسته‌بندی کالاها.
    /// </summary>
    private static void MapProductCategoryEndpoints(IEndpointRouteBuilder group)
    {
        // ================================================================
        // ایجاد دسته‌بندی کالا (POST)
        // ================================================================
        group.MapPost("/categories", async (
            Contract.CreateProductCategoryRequest request,
            ISender sender,
            CancellationToken ct) =>
        {
            var command = new CreateProductCategoryCommand(request.Name, request.ParentCategoryId);
            var result = await sender.Send(command, ct);

            if (!result.IsSuccess)
                return Results.BadRequest(new ErrorResponse(
                    "CATEGORY_CREATE_FAILED",
                    result.ErrorMessage!));

            var response = new Contract.CreateProductCategoryResponse(result.Value!.Id, result.Value.Name);
            return Results.Created($"/api/v1/inventory/categories/{response.Id}", response);
        })
        .RequireAuthorization(Permissions.Inventory.Category_Manage)
        .WithName("CreateProductCategory")
        .WithSummary("ایجاد دسته‌بندی کالا")
        .WithDescription("یک دسته‌بندی جدید در ساختار درختی کالاها ایجاد می‌کند.");

        // ================================================================
        // دریافت لیست دسته‌بندی‌های کالا (GET) — داده‌ی مرجع کم‌حساسیت
        // ================================================================
        group.MapGet("/categories", async (
            ISender sender,
            CancellationToken ct) =>
        {
            var result = await sender.Send(new GetCategoryListQuery(), ct);
            return Results.Ok(result.Value);
        })
        .RequireAuthorization() // فقط احراز هویت، بدون Permission خاص
        .WithName("GetCategoryList")
        .WithSummary("دریافت لیست دسته‌بندی‌های کالا")
        .WithDescription("لیست تمام دسته‌بندی‌های کالاهای شرکت جاری را بازمی‌گرداند.");
    }

    #endregion

    #region انبارها (Warehouses)

    /// <summary>
    /// ثبت اندپوینت‌های مربوط به انبارها.
    /// </summary>
    private static void MapWarehouseEndpoints(IEndpointRouteBuilder group)
    {
        // ================================================================
        // ایجاد انبار جدید (POST)
        // ================================================================
        group.MapPost("/warehouses", async (
            Contract.CreateWarehouseRequest request,
            ISender sender,
            CancellationToken ct) =>
        {
            var command = new CreateWarehouseCommand(
                request.Name,
                request.Code,
                request.Address,
                request.IsDefault);

            var result = await sender.Send(command, ct);

            if (!result.IsSuccess)
                return Results.BadRequest(new ErrorResponse(
                    "WAREHOUSE_CREATE_FAILED",
                    result.ErrorMessage!));

            var response = new Contract.CreateWarehouseResponse(result.Value!.Id, result.Value.Name);
            return Results.Created($"/api/v1/inventory/warehouses/{response.Id}", response);
        })
        .RequireAuthorization(Permissions.Inventory.Warehouse_Create)
        .WithName("CreateWarehouse")
        .WithSummary("ایجاد انبار جدید")
        .WithDescription("یک انبار جدید با کد یکتا در سطح شرکت ایجاد می‌کند.");

        // ================================================================
        // دریافت لیست انبارهای مجاز (GET)
        // ================================================================
        group.MapGet("/warehouses", async (
            ISender sender,
            CancellationToken ct) =>
        {
            var result = await sender.Send(new GetWarehouseListQuery(), ct);
            return Results.Ok(result.Value);
        })
        .RequireAuthorization(Permissions.Inventory.Warehouse_View)
        .WithName("GetWarehouseList")
        .WithSummary("دریافت لیست انبارهای مجاز")
        .WithDescription("لیست انبارهایی که کاربر جاری به آن‌ها دسترسی دارد را بازمی‌گرداند.");
    }

    #endregion

    #region کالاها (Products)

    /// <summary>
    /// ثبت اندپوینت‌های مربوط به کالاها.
    /// </summary>
    private static void MapProductEndpoints(IEndpointRouteBuilder group)
    {
        // ================================================================
        // ایجاد کالای جدید (POST)
        // ================================================================
        group.MapPost("/products", async (
            Contract.CreateProductRequest request,
            ISender sender,
            CancellationToken ct) =>
        {
            var command = new CreateProductCommand(
                request.Sku,
                request.Name,
                request.Description,
                request.Barcode,
                request.CategoryId,
                request.BaseUnitOfMeasureId,
                request.CostPriceAmount,
                request.CurrencyCode,
                request.MinimumStockLevel);

            var result = await sender.Send(command, ct);

            if (!result.IsSuccess)
                return Results.BadRequest(new ErrorResponse(
                    "PRODUCT_CREATE_FAILED",
                    result.ErrorMessage!));

            var response = new Contract.CreateProductResponse(result.Value!.Id, result.Value.Sku, result.Value.Name);
            return Results.Created($"/api/v1/inventory/products/{response.Id}", response);
        })
        .RequireAuthorization(Permissions.Inventory.Product_Create)
        .WithName("CreateProduct")
        .WithSummary("ایجاد کالای جدید")
        .WithDescription("یک کالای جدید با SKU یکتا و اطلاعات کامل ایجاد می‌کند.");

        // ================================================================
        // دریافت لیست کالاها (GET)
        // ================================================================
        group.MapGet("/products", async (
            ISender sender,
            CancellationToken ct) =>
        {
            var result = await sender.Send(new GetProductListQuery(), ct);
            return Results.Ok(result.Value);
        })
        .RequireAuthorization(Permissions.Inventory.Product_View)
        .WithName("GetProductList")
        .WithSummary("دریافت لیست کالاها")
        .WithDescription("لیست تمام کالاهای شرکت جاری را با اطلاعات پایه بازمی‌گرداند.");
    }

    #endregion

    #region تراکنش‌های موجودی (Stock Transactions)

    /// <summary>
    /// ثبت اندپوینت‌های مربوط به تراکنش‌های موجودی.
    /// </summary>
    private static void MapStockEndpoints(IEndpointRouteBuilder group)
    {
        // ================================================================
        // تنظیم دستی موجودی (Adjust Stock) - POST
        // ================================================================
        group.MapPost("/stock/adjust", async (
            Contract.AdjustStockRequest request,
            ISender sender,
            CancellationToken ct) =>
        {
            var command = new AdjustStockCommand(
                request.ProductId,
                request.WarehouseId,
                request.StorageLocationId,
                request.Quantity,
                request.IsIncrease,
                request.Note);

            var result = await sender.Send(command, ct);

            return result.IsSuccess
                ? Results.NoContent()
                : Results.BadRequest(new ErrorResponse(
                    "STOCK_ADJUST_FAILED",
                    result.ErrorMessage!));
        })
        .RequireAuthorization(Permissions.Inventory.Stock_Adjust)
        .WithName("AdjustStock")
        .WithSummary("تنظیم دستی موجودی")
        .WithDescription("موجودی یک کالا را در یک انبار مشخص افزایش یا کاهش می‌دهد.");

        // ================================================================
        // انتقال موجودی بین انبارها (Transfer Stock) - POST
        // ================================================================
        group.MapPost("/stock/transfer", async (
            Contract.TransferStockRequest request,
            ISender sender,
            CancellationToken ct) =>
        {
            var command = new TransferStockCommand(
                request.ProductId,
                request.SourceWarehouseId,
                request.DestinationWarehouseId,
                request.Quantity,
                request.Note);

            var result = await sender.Send(command, ct);

            return result.IsSuccess
                ? Results.NoContent()
                : Results.BadRequest(new ErrorResponse(
                    "STOCK_TRANSFER_FAILED",
                    result.ErrorMessage!));
        })
        .RequireAuthorization(Permissions.Inventory.Stock_Transfer)
        .WithName("TransferStock")
        .WithSummary("انتقال موجودی بین انبارها")
        .WithDescription("موجودی یک کالا را از یک انبار به انبار دیگر منتقل می‌کند.");

        // ================================================================
        // دریافت موجودی لحظه‌ای (Get Stock Level) - GET
        // ================================================================
        group.MapGet("/stock/level", async (
            Guid productId,
            Guid warehouseId,
            ISender sender,
            CancellationToken ct) =>
        {
            var result = await sender.Send(new GetStockLevelQuery(productId, warehouseId), ct);

            return result.IsSuccess
                ? Results.Ok(new { Quantity = result.Value })
                : Results.BadRequest(new ErrorResponse(
                    "STOCK_LEVEL_FAILED",
                    result.ErrorMessage!));
        })
        .RequireAuthorization(Permissions.Inventory.Stock_View)
        .WithName("GetStockLevel")
        .WithSummary("دریافت موجودی لحظه‌ای")
        .WithDescription("موجودی فعلی یک کالا را در یک انبار مشخص بازمی‌گرداند.");

        // ================================================================
        // ⭐ اصلاح (Reversal) یک تراکنش موجودی - POST
        // ================================================================
        group.MapPost("/stock/reverse", async (
            Contract.ReverseStockMovementRequest request,
            ISender sender,
            CancellationToken ct) =>
        {
            var command = new ReverseStockMovementCommand(
                request.OriginalMovementId,
                request.Reason);

            var result = await sender.Send(command, ct);

            return result.IsSuccess
                ? Results.NoContent()
                : Results.BadRequest(new ErrorResponse(
                    "STOCK_REVERSE_FAILED",
                    result.ErrorMessage!));
        })
        .RequireAuthorization(Permissions.Inventory.Stock_Reverse)
        .WithName("ReverseStockMovement")
        .WithSummary("اصلاح (Reversal) یک تراکنش موجودی")
        .WithDescription("یک تراکنش موجودی اشتباه را با ثبت یک تراکنش معکوس اصلاح می‌کند. (فقط Admin)");

        // ================================================================
        // ⭐ اصلاح کامل یک انتقال (Reverse Transfer) - POST
        // ================================================================
        // سناریو: کاربر با نقش Admin می‌خواهد یک انتقال اشتباه بین دو انبار را
        // به‌طور کامل برگشت (Reversal) کند. این عملیات هر دو طرف انتقال
        // (مبدأ و مقصد) را به‌طور هم‌زمان و اتمیک اصلاح می‌کند.
        // 
        // ⚠️ مجوز موردنیاز: Stock_Reverse (فقط Admin)
        // ================================================================
        group.MapPost("/stock/reverse-transfer", async (
            Contract.ReverseTransferRequest request,
            ISender sender,
            CancellationToken ct) =>
        {
            var command = new ReverseTransferCommand(
                request.AnyMovementId,
                request.Reason);

            var result = await sender.Send(command, ct);

            return result.IsSuccess
                ? Results.NoContent()
                : Results.BadRequest(new ErrorResponse(
                    "TRANSFER_REVERSE_FAILED",
                    result.ErrorMessage!));
        })
        .RequireAuthorization(Permissions.Inventory.Stock_Reverse)
        .WithName("ReverseTransfer")
        .WithSummary("اصلاح کامل یک انتقال بین انبارها")
        .WithDescription("یک انتقال اشتباه بین دو انبار را با ثبت تراکنش‌های معکوس در هر دو طرف اصلاح می‌کند. (فقط Admin)");

        // ================================================================
        // ⭐ دریافت تاریخچهٔ تراکنش‌های موجودی (Stock Movement History) - GET
        // ================================================================
        group.MapGet("/stock/history", async (
            Guid productId,
            Guid warehouseId,
            ISender sender,
            CancellationToken ct) =>
        {
            var result = await sender.Send(new GetStockMovementHistoryQuery(productId, warehouseId), ct);

            return result.IsSuccess
                ? Results.Ok(result.Value)
                : Results.BadRequest(new ErrorResponse(
                    "STOCK_HISTORY_FAILED",
                    result.ErrorMessage!));
        })
        .RequireAuthorization(Permissions.Inventory.Stock_View)
        .WithName("GetStockMovementHistory")
        .WithSummary("دریافت تاریخچهٔ تراکنش‌های موجودی")
        .WithDescription("تاریخچهٔ کامل تراکنش‌های موجودی یک کالا را در یک انبار مشخص بازمی‌گرداند. (گزارش کاردکس)");
    }

    #endregion

    #region گزارش‌ها (Reports)

    /// <summary>
    /// ثبت اندپوینت‌های مربوط به گزارش‌های انبار.
    /// </summary>
    /// <remarks>
    /// <para><b>مطابق با سند ۳، بخش ۶ (گزارش‌های انبار):</b></para>
    /// <list type="bullet">
    /// <item><b>Low Stock Report:</b> کالاهایی که موجودی آنها از حد هشدار کمتر است.</item>
    /// <item><b>Inventory Valuation Report:</b> ارزش ریالی کل موجودی هر انبار.</item>
    /// </list>
    /// <para/>
    /// <b>مجوز موردنیاز:</b> <c>Permissions.Inventory.Report_View</c> برای هر دو گزارش.
    /// </remarks>
    private static void MapReportEndpoints(IEndpointRouteBuilder group)
    {
        // ================================================================
        // ⭐ گزارش کالاهای کم‌موجود (Low Stock Report) - GET
        // ================================================================
        group.MapGet("/reports/low-stock", async (
            ISender sender,
            CancellationToken ct) =>
        {
            var result = await sender.Send(new GetLowStockProductsQuery(), ct);
            return Results.Ok(result.Value);
        })
        .RequireAuthorization(Permissions.Inventory.Report_View)
        .WithName("GetLowStockReport")
        .WithSummary("گزارش کالاهای کم‌موجود")
        .WithDescription("لیست کالاهایی که موجودی فعلی‌شان از حداقل تعیین‌شده کمتر است را بازمی‌گرداند.");

        // ================================================================
        // ⭐ گزارش ارزش موجودی انبار (Inventory Valuation Report) - GET
        // ================================================================
        group.MapGet("/reports/valuation", async (
            Guid warehouseId,
            ISender sender,
            CancellationToken ct) =>
        {
            var result = await sender.Send(new GetInventoryValuationQuery(warehouseId), ct);

            return result.IsSuccess
                ? Results.Ok(result.Value)
                : Results.BadRequest(new ErrorResponse(
                    "VALUATION_FAILED",
                    result.ErrorMessage!));
        })
        .RequireAuthorization(Permissions.Inventory.Report_View)
        .WithName("GetInventoryValuationReport")
        .WithSummary("گزارش ارزش موجودی انبار")
        .WithDescription("ارزش ریالی/ارزی کل موجودی یک انبار را بر اساس قیمت تمام‌شده محاسبه می‌کند.");
    }

    #endregion
}