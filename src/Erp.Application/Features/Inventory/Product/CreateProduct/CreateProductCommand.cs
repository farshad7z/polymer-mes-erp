using Erp.Application.Common.Behaviors;
using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Inventory.Products.CreateProduct;

/// <summary>
/// درخواست ثبت یک کالای جدید — طبق سند ۳، بخش ۷.۱ (ایجاد کالا).
/// </summary>
/// <remarks>
/// <para><b>پارامترهای ضروری:</b></para>
/// <list type="bullet">
/// <item><b>Sku:</b> کد یکتای کالا در سطح Tenant — برای گزارش‌گیری، بارکد و مکاتبات استفاده می‌شود.
/// یکتایی آن در Handler با کوئری روی دیتابیس بررسی می‌گردد (و با Unique Index در دیتابیس تضمین می‌شود).</item>
/// <item><b>Name:</b> نام نمایشی کالا — نمی‌تواند خالی باشد.</item>
/// <item><b>CategoryId:</b> شناسه‌ی دسته‌بندی که کالا به آن تعلق دارد — باید از قبل در سیستم تعریف شده باشد.</item>
/// <item><b>BaseUnitOfMeasureId:</b> شناسه‌ی واحد پایه‌ی کالا — تمام موجودی بر اساس این واحد ذخیره می‌شود.
/// این واحد مبنای تمام تبدیل‌های واحد (ProductUnitConversion) خواهد بود.</item>
/// <item><b>CostPriceAmount + CurrencyCode:</b> قیمت خرید هر واحد از کالا (به‌صورت Money) — مبنای ارزش‌گذاری موجودی.</item>
/// <item><b>MinimumStockLevel:</b> حداقل موجودی هشدار — برای تشخیص زمان سفارش‌دهی مجدد استفاده می‌شود (باید ≥ ۰ باشد).</item>
/// </list>
/// <para/>
/// <b>پارامترهای اختیاری:</b>
/// <list type="bullet">
/// <item><b>Description:</b> توضیحات تکمیلی کالا (حداکثر ۲۰۰۰ کاراکتر).</item>
/// <item><b>Barcode:</b> بارکد کالا (اختیاری) — برای یکپارچگی با دستگاه‌های اسکنر.</item>
/// </list>
/// <para/>
/// <b>قوانین Business (مطابق با سند ۳، بخش ۷.۱ و اصلاحات Grok):</b>
/// <list type="number">
/// <item>هر Product باید حداقل یک <see cref="ProductUnitConversion"/> با <c>IsDefaultForPurchase = true</c>
/// و یک <see cref="ProductUnitConversion"/> با <c>IsDefaultForSale = true</c> داشته باشد.
/// این قانون در <see cref="CreateProductHandler"/> با ایجاد خودکار یک تبدیل (واحد پایه به خودش، ضریب ۱)
/// تضمین می‌شود.</item>
/// <item><c>BaseUnitOfMeasureId</c> پس از اولین <see cref="StockMovement"/> قابل تغییر نیست (قانون در Handler بررسی می‌شود).</item>
/// <item><c>SKU</c> باید در سطح Tenant یکتا باشد.</item>
/// </list>
/// <para/>
/// <b>تراکنش‌گرا (Transactional):</b>
/// این Command پیاده‌ساز <see cref="ITransactionalRequest"/> است، بنابراین توسط
/// <see cref="TransactionBehavior{TRequest,TResponse}"/> در یک تراکنش دیتابیسی اجرا می‌شود،
/// تا ایجاد Product و ProductUnitConversion پیش‌فرض هماهنگ با هم ذخیره شوند.
/// </remarks>
public sealed record CreateProductCommand(
    string Sku,
    string Name,
    string? Description,
    string? Barcode,
    Guid CategoryId,
    Guid BaseUnitOfMeasureId,
    decimal CostPriceAmount,
    string CurrencyCode,
    decimal MinimumStockLevel
) : IRequest<Result<CreateProductResponse>>, ITransactionalRequest;

/// <summary>
/// پاسخ موفقیت‌آمیز ثبت کالای جدید.
/// </summary>
/// <param name="Id">شناسه‌ی یکتای کالای ایجادشده.</param>
/// <param name="Sku">کد کالا (برای تأیید و نمایش).</param>
/// <param name="Name">نام کالا (برای تأیید و نمایش).</param>
public sealed record CreateProductResponse(
    Guid Id,
    string Sku,
    string Name
);