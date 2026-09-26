using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Inventory.Reports.GetLowStockProducts;

/// <summary>
/// درخواست (Query) برای دریافت گزارش کالاهایی که موجودی فعلی‌شان از حداقل تعیین‌شده کمتر است.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۶ (گزارش‌های انبار - Low Stock Report):</b></para>
/// <para><b>سناریوی استفاده:</b></para>
/// این Query زمانی استفاده می‌شود که کاربر نیاز به شناسایی کالاهایی دارد که موجودی آنها
/// به زیر سطح هشدار (MinimumStockLevel) رسیده است. این گزارش به مدیران انبار کمک می‌کند
/// تا به‌موقع سفارش خرید ثبت کنند و از کمبود موجودی جلوگیری نمایند.
/// <para/>
/// <b>کاربردها:</b>
/// <list type="bullet">
/// <item>داشبورد مدیریتی برای نمایش هشدارهای کمبود موجودی</item>
/// <item>تولید خودکار سفارش‌های خرید بر اساس کالاهای کم‌موجود</item>
/// <item>گزارش‌های دوره‌ای برای برنامه‌ریزی تأمین مواد</item>
/// <item>اطلاع‌رسانی به واحد خرید برای اقدام به‌موقع</item>
/// </list>
/// <para/>
/// <b>دسترسی و امنیت (طبق سند ۳، بخش ۸.۲ و سند ۲، بخش ۷.۵):</b>
/// <list type="bullet">
/// <item>این Query نیاز به مجوز <c>Permissions.Inventory.Report_View</c> دارد.</item>
/// <item>کاربر فقط انبارهایی را می‌بیند که به آن‌ها دسترسی دارد
/// (بر اساس <see cref="UserWarehouseAccess"/> در Handler بررسی می‌شود).</item>
/// <item>Tenant Isolation توسط Global Query Filter تضمین می‌شود.</item>
/// </list>
/// <para/>
/// <b>نکتهٔ معماری (Performance & Scalability):</b>
/// <list type="bullet">
/// <item>این Query از <see cref="AsNoTracking"/> برای بهینه‌سازی عملکرد استفاده می‌کند.</item>
/// <item>محاسبه‌ی موجودی فعلی با استفاده از <see cref="StockMovement.SignedQuantity"/>
/// (که در لایهٔ Domain ذخیره می‌شود) انجام می‌شود تا از محاسبات سنگین در زمان اجرا جلوگیری شود.</item>
/// <item>در صورت افزایش تعداد کالاها (بیش از ۱۰۰۰۰ رکورد)، نیاز به صفحه‌بندی (Pagination)
/// خواهد بود که در نسخه‌های بعدی قابل‌افزودن است.</item>
/// </list>
/// </remarks>
public sealed record GetLowStockProductsQuery : IRequest<Result<List<LowStockItemDto>>>;

/// <summary>
/// نمای خلاصه (Summary View) از یک کالای کم‌موجود برای نمایش در گزارش.
/// </summary>
/// <param name="ProductId">شناسهٔ یکتای کالا.</param>
/// <param name="Sku">کد کالا — برای نمایش و ارجاع.</param>
/// <param name="ProductName">نام کالا — برای نمایش در گزارش.</param>
/// <param name="WarehouseId">شناسهٔ انباری که موجودی در آن کم است.</param>
/// <param name="WarehouseName">نام انبار — برای نمایش در گزارش.</param>
/// <param name="CurrentStock">موجودی فعلی کالا در انبار مشخص.</param>
/// <param name="MinimumStockLevel">حداقل موجودی تعیین‌شده برای کالا (سطح هشدار).</param>
/// <remarks>
/// <para><b>چرا فقط این فیلدها انتخاب شده‌اند؟</b></para>
/// <list type="bullet">
/// <item><b>ProductId / Sku / ProductName:</b> اطلاعات پایه کالا برای شناسایی و ارجاع.</item>
/// <item><b>WarehouseId / WarehouseName:</b> اطلاعات انبار برای مشخص کردن محل کمبود.</item>
/// <item><b>CurrentStock:</b> موجودی فعلی برای مقایسه با حداقل.</item>
/// <item><b>MinimumStockLevel:</b> سطح هشدار برای نمایش میزان فاصله تا کمبود بحرانی.</item>
/// </list>
/// <para/>
/// <b>فیلدهای حذف‌شده از نمای لیست (برای کاهش حجم پاسخ):</b>
/// <list type="bullet">
/// <item><b>CategoryName:</b> دسته‌بندی — در صورت نیاز به گروه‌بندی، می‌توان در نسخه‌های بعدی اضافه کرد.</item>
/// <item><b>ShortageAmount:</b> میزان کمبود (MinimumStockLevel - CurrentStock) — در صورت نیاز، قابل‌محاسبه در سمت کلاینت.</item>
/// <item><b>UnitOfMeasure:</b> واحد اندازه‌گیری — در صورت نیاز، می‌توان از Product.BaseUnitOfMeasureId استفاده کرد.</item>
/// </list>
/// </remarks>
public sealed record LowStockItemDto(
    Guid ProductId,
    string Sku,
    string ProductName,
    Guid WarehouseId,
    string WarehouseName,
    decimal CurrentStock,
    decimal MinimumStockLevel);
