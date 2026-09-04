using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Inventory.Stock.GetStockMovementHistory;

/// <summary>
/// درخواست (Query) برای دریافت تاریخچهٔ کامل تراکنش‌های موجودی یک کالا در یک انبار مشخص.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۶ (گزارش کاردکس کالا - Stock Card Report):</b></para>
/// <para><b>سناریوی استفاده:</b></para>
/// این Query زمانی استفاده می‌شود که کاربر نیاز به مشاهدهٔ تاریخچهٔ کامل تغییرات موجودی
/// یک کالا در یک انبار خاص دارد. این اطلاعات پایه‌ی گزارش «کاردکس کالا» است که در
/// حسابداری و مدیریت انبار برای پیگیری ورود/خروج‌ها و محاسبهٔ بهای تمام‌شده استفاده می‌شود.
/// <para/>
/// <b>کاربردها:</b>
/// <list type="bullet">
/// <item>گزارش کاردکس کالا برای نمایش در صفحهٔ جزئیات کالا</item>
/// <item>تحلیل تاریخچهٔ موجودی برای شناسایی الگوهای مصرف</item>
/// <item>بررسی تراکنش‌های اشتباه و اصلاحات (Reversal)</item>
/// <item>استفاده در ماژول حسابداری برای محاسبهٔ بهای تمام‌شدهٔ کالای فروش‌رفته (COGS)</item>
/// </list>
/// <para/>
/// <b>دسترسی و امنیت (طبق سند ۳، بخش ۸.۲):</b>
/// این Query نیاز به مجوز <c>Permissions.Inventory.Stock_View</c> دارد.
/// همچنین کاربر باید به انبار موردنظر دسترسی خواندن داشته باشد (در Handler بررسی می‌شود).
/// <para/>
/// <b>نکتهٔ معماری:</b>
/// این Query از <see cref="AsNoTracking"/> استفاده می‌کند زیرا یک عملیات خواندنی خالص است
/// و هیچ تغییری در داده‌ها ایجاد نمی‌کند.
/// </remarks>
public sealed record GetStockMovementHistoryQuery(
    /// <summary>
    /// شناسهٔ کالا — تاریخچهٔ تراکنش‌های این کالا نمایش داده می‌شود.
    /// </summary>
    Guid ProductId,

    /// <summary>
    /// شناسهٔ انبار — تاریخچهٔ تراکنش‌های این انبار نمایش داده می‌شود.
    /// </summary>
    Guid WarehouseId
) : IRequest<Result<List<StockMovementHistoryItemDto>>>;

/// <summary>
/// نمای خلاصه (Summary View) از یک تراکنش موجودی برای نمایش در گزارش کاردکس.
/// </summary>
/// <param name="Id">شناسهٔ یکتای تراکنش.</param>
/// <param name="MovementType">نوع حرکت (In, Out, TransferIn, TransferOut, AdjustmentIn, AdjustmentOut) — به‌صورت رشته.</param>
/// <param name="Quantity">مقدار تغییر موجودی (همیشه مثبت، جهت توسط <see cref="MovementType"/> مشخص می‌شود).</param>
/// <param name="ReferenceType">منشأ تراکنش (Manual, PurchaseOrder, SalesOrder, Transfer, Reversal, ...) — به‌صورت رشته.</param>
/// <param name="CreatedAt">زمان ثبت تراکنش (برای نمایش در گزارش به‌صورت تاریخ و ساعت).</param>
/// <param name="Note">یادداشت یا توضیح ثبت‌شده برای تراکنش.</param>
/// <param name="IsReversed">نشان‌دهندهٔ این‌که آیا این تراکنش توسط یک تراکنش Reversal برگشت خورده است یا خیر.</param>
/// <remarks>
/// <para><b>چرا فقط این فیلدها انتخاب شده‌اند؟</b></para>
/// <list type="bullet">
/// <item><b>Id:</b> برای ارجاع به تراکنش در عملیات‌های بعدی (مثلاً مشاهدهٔ جزئیات).</item>
/// <item><b>MovementType:</b> جهت تغییر موجودی — برای محاسبه‌ی مانده موجودی در گزارش کاردکس.</item>
/// <item><b>Quantity:</b> مقدار تغییر — برای نمایش در ستون «ورود» یا «خروج».</item>
/// <item><b>ReferenceType:</b> منشأ تراکنش — برای تشخیص نوع سند (خرید، فروش، انتقال، ...).</item>
/// <item><b>CreatedAt:</b> زمان ثبت — برای مرتب‌سازی و نمایش تاریخچه به‌ترتیب زمان.</item>
/// <item><b>Note:</b> یادداشت — برای توضیحات تکمیلی کاربر.</item>
/// <item><b>IsReversed:</b> وضعیت برگشت — برای نمایش این‌که آیا این تراکنش اصلاح شده است یا خیر.</item>
/// </list>
/// <para/>
/// <b>فیلدهای حذف‌شده از نمای لیست (برای کاهش حجم پاسخ):</b>
/// <list type="bullet">
/// <item><b>WarehouseId:</b> نیازی به نمایش نیست (چون Query برای یک انبار خاص است).</item>
/// <item><b>ProductId:</b> نیازی به نمایش نیست (چون Query برای یک کالا خاص است).</item>
/// <item><b>StorageLocationId:</b> در صورت نیاز به نمایش مکان دقیق، می‌توان در نسخه‌های بعدی اضافه کرد.</item>
/// <item><b>UnitCost:</b> قیمت واحد — در گزارش کاردکس معمولاً به‌همراه موجودی نهایی نمایش داده می‌شود، اما در نمای لیست نیازی نیست.</item>
/// <item><b>ReferenceId:</b> شناسهٔ سند مبدأ — در صورت نیاز به لینک به سند اصلی، می‌توان در نسخه‌های بعدی اضافه کرد.</item>
/// <item><b>RelatedMovementId:</b> شناسهٔ تراکنش مرتبط — برای نمایش ارتباط بین TransferIn/Out یا Reversal.</item>
/// </list>
/// <para/>
/// <b>سناریوهای استفاده از DTO:</b>
/// <list type="bullet">
/// <item><b>گزارش کاردکس کالا:</b> نمایش تاریخچهٔ کامل ورود/خروج‌ها با مانده‌گیری.</item>
/// <item><b>صفحهٔ جزئیات کالا:</b> نمایش تراکنش‌های اخیر در بخش تاریخچه.</item>
/// <item><b>حسابداری:</b> به‌عنوان منبع داده برای محاسبهٔ بهای تمام‌شده (FIFO/Weighted Average).</item>
/// <item><b>حسابرسی (Audit):</b> بررسی تاریخچهٔ تغییرات موجودی برای ردیابی خطاها.</item>
/// </list>
/// </remarks>
public sealed record StockMovementHistoryItemDto(
    Guid Id,
    string MovementType,
    decimal Quantity,
    string ReferenceType,
    DateTime CreatedAt,
    string? Note,
    bool IsReversed);

