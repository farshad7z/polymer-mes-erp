namespace Erp.Shared.Contracts.Inventory;

/// <summary>
/// قراردادهای HTTP ماژول انبار (Inventory) — طبق همان الگوی RoleContracts / UserContracts
/// که در این گفتگو تثبیت شد.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳ (ماژول انبار و موجودی) و الگوی Contracts در لایه‌ی Shared:</b></para>
/// <para><b>۱. جایگاه و نقش Contracts در معماری:</b></para>
/// این فایل شامل تمام <b>قراردادهای ورودی/خروجی (Request/Response)</b> مربوط به
/// ماژول انبار است که در لایه‌های <see cref="Erp.Api"/> (برای دریافت درخواست‌های HTTP)
/// و <see cref="Erp.Web"/> (برای ارسال درخواست به API) استفاده می‌شوند.
/// <para/>
/// <b>۲. تفکیک از لایه‌ی Application:</b>
/// <list type="bullet">
/// <item>این Contracts صرفاً برای ارتباطات HTTP (لایه‌ی Presentation) طراحی شده‌اند.</item>
/// <item>هر Request در این فایل، معادل یک Command یا Query در لایه‌ی <see cref="Erp.Application"/>
/// است (مانند <see cref="CreateProductCommand"/>).</item>
/// <item>این قراردادها هیچ وابستگی مستقیمی به موجودیت‌های Domain (مانند <see cref="Product"/>) ندارند
/// و صرفاً یک لایه‌ی انتزاعی (Abstraction) برای انتقال داده هستند.</item>
/// </list>
/// <para/>
/// <b>۳. الگوی نام‌گذاری:</b>
/// <list type="bullet">
/// <item>Requestها با پسوند <c>Request</c> و Responseها با پسوند <c>Response</c> نام‌گذاری شده‌اند
/// (مانند <see cref="CreateProductRequest"/> و <see cref="CreateProductResponse"/>).</item>
/// <item>برای Queryهای خواندنی (مانند لیست کالاها و انبارها)، از پسوند <c>Response</c> برای آیتم‌های
/// لیست استفاده شده است (مانند <see cref="ProductListItemResponse"/>).</item>
/// <item>پاسخ‌های Queryها (لیست‌ها) از <see cref="List{T}"/> در لایه‌ی Application استفاده می‌کنند
/// که در اینجا معادل آن‌ها را در قالب <c>List&lt;ProductListItemResponse&gt;</c> در Swagger/OpenAPI
/// نمایش می‌دهند.</item>
/// </list>
/// <para/>
/// <b>۴. هماهنگی با سند ۳ (ماژول انبار):</b>
/// تمام قراردادهای تعریف‌شده در این فایل، بر اساس موجودیت‌ها و سناریوهای تعریف‌شده در سند ۳
/// (بخش‌های ۳ تا ۷) طراحی شده‌اند و عملیات‌های CRUD اصلی ماژول انبار را پوشش می‌دهند:
/// <list type="bullet">
/// <item><b>مدیریت واحدهای اندازه‌گیری:</b> <see cref="CreateUnitOfMeasureRequest"/></item>
/// <item><b>مدیریت دسته‌بندی کالاها:</b> <see cref="CreateProductCategoryRequest"/></item>
/// <item><b>مدیریت کالاها:</b> <see cref="CreateProductRequest"/> و <see cref="ProductListItemResponse"/></item>
/// <item><b>مدیریت انبارها:</b> <see cref="CreateWarehouseRequest"/> و <see cref="WarehouseListItemResponse"/></item>
/// <item><b>تراکنش‌های موجودی:</b> <see cref="AdjustStockRequest"/> و <see cref="TransferStockRequest"/></item>
/// </list>
/// <para/>
/// <b>۵. امنیت و اعتبارسنجی (Validation):</b>
/// تمام Requestها در لایهٔ <see cref="Erp.Api"/> (با استفاده از FluentValidation یا DataAnnotations)
/// اعتبارسنجی می‌شوند. این Contracts صرفاً ساختار داده را تعریف می‌کنند و مسئولیتی در قبال
/// اعتبارسنجی ندارند.
/// </remarks>
public sealed record CreateUnitOfMeasureRequest(
    string Name,
    string Symbol,
    string UnitType);

public sealed record CreateUnitOfMeasureResponse(
    Guid Id,
    string Name);

public sealed record CreateProductCategoryRequest(
    string Name,
    Guid? ParentCategoryId);

public sealed record CreateProductCategoryResponse(
    Guid Id,
    string Name);

public sealed record CreateWarehouseRequest(
    string Name,
    string Code,
    string? Address,
    bool IsDefault);

public sealed record CreateWarehouseResponse(
    Guid Id,
    string Name);

public sealed record CreateProductRequest(
    string Sku,
    string Name,
    string? Description,
    string? Barcode,
    Guid CategoryId,
    Guid BaseUnitOfMeasureId,
    decimal CostPriceAmount,
    string CurrencyCode,
    decimal MinimumStockLevel);

public sealed record CreateProductResponse(
    Guid Id,
    string Sku,
    string Name);

public sealed record AdjustStockRequest(
    Guid ProductId,
    Guid WarehouseId,
    Guid? StorageLocationId,
    decimal Quantity,
    bool IsIncrease,
    string? Note);

public sealed record TransferStockRequest(
    Guid ProductId,
    Guid SourceWarehouseId,
    Guid DestinationWarehouseId,
    decimal Quantity,
    string? Note);

public sealed record ProductListItemResponse(
    Guid Id,
    string Sku,
    string Name,
    string CategoryName,
    bool IsActive);

public sealed record WarehouseListItemResponse(
    Guid Id,
    string Name,
    string Code,
    bool IsDefault);

public sealed record CategoryOptionResponse(
    Guid Id,
    string Name, 
    Guid? ParentCategoryId);

public sealed record UnitOfMeasureOptionResponse(
    Guid Id,
    string Name, 
    string Symbol);

public sealed record ReverseStockMovementRequest(Guid OriginalMovementId, string? Reason);
public sealed record StockMovementHistoryItemResponse(
    Guid Id, string MovementType, decimal Quantity, string ReferenceType,
    DateTime CreatedAt, string? Note, bool IsReversed);

public sealed record LowStockItemResponse(
    Guid ProductId, string Sku, string ProductName,
    Guid WarehouseId, string WarehouseName,
    decimal CurrentStock, decimal MinimumStockLevel);

public sealed record InventoryValuationResponse(
    Guid WarehouseId, string WarehouseName, decimal TotalValue, string CurrencyCode,
    List<InventoryValuationLineResponse> Lines);
public sealed record InventoryValuationLineResponse(
    Guid ProductId, string Sku, string ProductName, decimal Quantity, decimal LineValue);

public sealed record ReverseTransferRequest(Guid AnyMovementId, string? Reason);