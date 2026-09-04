using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Inventory.Reports.GetInventoryValuation;

/// <summary>
/// درخواست (Query) برای دریافت گزارش ارزش ریالی/ارزی کل موجودی یک انبار مشخص.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۶ (گزارش‌های انبار - Inventory Valuation Report):</b></para>
/// <para><b>سناریوی استفاده:</b></para>
/// این Query زمانی استفاده می‌شود که کاربر نیاز به مشاهدهٔ ارزش کل موجودی یک انبار
/// بر اساس قیمت تمام‌شده (Cost Price) هر کالا دارد. این گزارش در صورت‌های مالی
/// و برای محاسبهٔ ارزش دارایی‌های جاری شرکت (موجودی کالا) حیاتی است.
/// <para/>
/// <b>کاربردها:</b>
/// <list type="bullet">
/// <item>صورت‌های مالی (ترازنامه) برای گزارش ارزش موجودی</item>
/// <item>تحلیل ارزش موجودی در انبارهای مختلف</item>
/// <item>برنامه‌ریزی مالی و بودجه‌بندی</item>
/// <item>بررسی تأثیر تغییرات قیمت بر ارزش موجودی</item>
/// </list>
/// <para/>
/// <b>دسترسی و امنیت (طبق سند ۳، بخش ۸.۲ و سند ۲، بخش ۷.۵):</b>
/// <list type="bullet">
/// <item>این Query نیاز به مجوز <c>Permissions.Inventory.Report_View</c> دارد.</item>
/// <item>کاربر باید به انبار موردنظر دسترسی خواندن داشته باشد
/// (با <see cref="IResourceAccessChecker"/> بررسی می‌شود).</item>
/// <item>Tenant Isolation توسط Global Query Filter تضمین می‌شود.</item>
/// </list>
/// <para/>
/// <b>نکتهٔ معماری (Performance & Scalability):</b>
/// <list type="bullet">
/// <item>این Query از <see cref="AsNoTracking"/> برای بهینه‌سازی عملکرد استفاده می‌کند.</item>
/// <item>محاسبهٔ موجودی فعلی با استفاده از <see cref="StockMovement.SignedQuantity"/>
/// (که در لایهٔ Domain ذخیره می‌شود) انجام می‌شود.</item>
/// <item>ارزش هر کالا از ضرب موجودی در قیمت تمام‌شده (<see cref="Product.CostPrice"/>)
/// محاسبه می‌شود.</item>
/// <item>در صورت افزایش تعداد کالاها (بیش از ۱۰۰۰۰ رکورد)، نیاز به صفحه‌بندی
/// (Pagination) خواهد بود که در نسخه‌های بعدی قابل‌افزودن است.</item>
/// </list>
/// </remarks>
public sealed record GetInventoryValuationQuery(
    /// <summary>
    /// شناسهٔ انباری که گزارش ارزش موجودی برای آن محاسبه می‌شود.
    /// </summary>
    Guid WarehouseId
) : IRequest<Result<InventoryValuationDto>>;

/// <summary>
/// پاسخ گزارش ارزش موجودی یک انبار.
/// </summary>
/// <param name="WarehouseId">شناسهٔ انبار.</param>
/// <param name="WarehouseName">نام انبار — برای نمایش در گزارش.</param>
/// <param name="TotalValue">ارزش کل موجودی انبار (جمع تمام خطوط).</param>
/// <param name="CurrencyCode">کد ارز (از <see cref="Money.CurrencyCode"/> محصولات).</param>
/// <param name="Lines">لیست جزئیات ارزش هر کالا در انبار.</param>
/// <remarks>
/// <para><b>محاسبهٔ ارزش کل (TotalValue):</b></para>
/// جمع تمام <c>LineValue</c>ها که از <c>Quantity × CostPrice.Amount</c> محاسبه می‌شود.
/// </remarks>
public sealed record InventoryValuationDto(
    Guid WarehouseId,
    string WarehouseName,
    decimal TotalValue,
    string CurrencyCode,
    List<InventoryValuationLineDto> Lines);

/// <summary>
/// نمای یک خط از گزارش ارزش موجودی — مربوط به یک کالا.
/// </summary>
/// <param name="ProductId">شناسهٔ کالا.</param>
/// <param name="Sku">کد کالا — برای نمایش در گزارش.</param>
/// <param name="ProductName">نام کالا — برای نمایش در گزارش.</param>
/// <param name="Quantity">موجودی فعلی کالا در انبار.</param>
/// <param name="LineValue">ارزش کل این کالا (Quantity × CostPrice).</param>
/// <remarks>
/// <para><b>چرا فقط این فیلدها انتخاب شده‌اند؟</b></para>
/// <list type="bullet">
/// <item><b>ProductId / Sku / ProductName:</b> اطلاعات پایه کالا برای شناسایی.</item>
/// <item><b>Quantity:</b> موجودی فعلی برای محاسبهٔ ارزش.</item>
/// <item><b>LineValue:</b> ارزش کل این کالا (برای جمع‌بندی).</item>
/// </list>
/// <para/>
/// <b>فیلدهای حذف‌شده از نمای لیست (برای کاهش حجم پاسخ):</b>
/// <list type="bullet">
/// <item><b>UnitCost:</b> قیمت هر واحد — در صورت نیاز به نمایش، می‌توان در نسخه‌های بعدی اضافه کرد.</item>
/// <item><b>CategoryName:</b> دسته‌بندی — در صورت نیاز به گروه‌بندی، می‌توان در نسخه‌های بعدی اضافه کرد.</item>
/// </list>
/// </remarks>
public sealed record InventoryValuationLineDto(
    Guid ProductId,
    string Sku,
    string ProductName,
    decimal Quantity,
    decimal LineValue);

