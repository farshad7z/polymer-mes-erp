using System.Data;
using Erp.Application.Common.Behaviors;
using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Inventory.Stock.ReverseStockMovement;

/// <summary>
/// درخواست اصلاح (Reversal) یک تراکنش موجودی قبلی — طبق سند ۳، بخش ۳
/// (اصل Immutable Ledger) و سناریوی ۷.۳.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۷.۳ (اصلاح تراکنش‌ها) و سند ۳، بخش ۳ (Immutable Ledger):</b></para>
/// <para><b>۱. سناریوی استفاده:</b></para>
/// این Command زمانی استفاده می‌شود که یک تراکنش موجودی به‌اشتباه ثبت شده است
/// (مثلاً به‌جای ۱۰ عدد، ۱۰۰ عدد وارد شده) و کاربر با نقش مناسب (Admin)
/// می‌خواهد آن را اصلاح کند. به‌جای ویرایش یا حذف تراکنش اصلی (که با اصل
/// Immutable Ledger در تضاد است)، یک تراکنش جدید با جهت مخالف ثبت می‌شود.
/// <para/>
/// <b>۲. جریان منطقی (Business Logic):</b>
/// <list type="number">
/// <item>تراکنش اصلی (<see cref="StockMovement"/>) با شناسهٔ داده‌شده بارگذاری می‌شود.</item>
/// <item>بررسی می‌شود که آیا این تراکنش قبلاً برگشت (Reversal) خورده است یا خیر
/// (جلوگیری از برگشت مجدد).</item>
/// <item>بررسی می‌شود که این تراکنش از نوع Transfer نباشد (طبق محدودیت شناخته‌شده).</item>
/// <item>در صورت <c>Out</c> بودن تراکنش اصلی، موجودی فعلی برای <c>In</c> شدن
/// (برگشت) کافی است.</item>
/// <item>یک <see cref="StockMovement"/> جدید با جهت مخالف و <see cref="ReferenceType.Reversal"/>
/// ثبت می‌شود که به تراکنش اصلی ارجاع می‌دهد (<c>RelatedMovementId</c>).</item>
/// </list>
/// <para/>
/// <b>۳. امنیت و مجوزها (طبق سند ۳، بخش ۸.۳):</b>
/// این عملیات نیاز به مجوز <c>Permissions.Inventory.Stock_Reverse</c> دارد
/// و فقط برای کاربران با نقش Admin یا ارشد قابل‌دسترس است. Warehouse Operator
/// نمی‌تواند این عملیات را انجام دهد.
/// <para/>
/// <b>۴. کنترل هم‌روندی (Concurrency):</b>
/// این Command پیاده‌ساز <see cref="ITransactionalRequest"/> است و سطح ایزوله‌سازی
/// <see cref="IsolationLevel.Serializable"/> را درخواست می‌کند (همانند
/// <see cref="AdjustStockCommand"/> و <see cref="TransferStockCommand"/>).
/// دلیل: این یک عملیات Read-Modify-Write روی موجودی مشترک است (خواندن موجودی فعلی
/// برای تأیید کفایت، سپس نوشتن تراکنش جدید) — همان کلاس ریسک Race Condition.
/// <para/>
/// <b>۵. Edge Cases پوشش‌داده‌شده:</b>
/// <list type="bullet">
/// <item><b>تراکنش اصلی وجود ندارد:</b> خطای «تراکنش مورد نظر یافت نشد.»</item>
/// <item><b>تراکنش قبلاً برگشت خورده است:</b> خطای «این تراکنش قبلاً برگشت خورده است.»</item>
/// <item><b>موجودی ناکافی برای برگشت (در صورت Out بودن اصلی):</b>
/// خطای «موجودی کافی نیست. موجود: X، درخواستی: Y»</item>
/// <item><b>تلاش برای برگشت یک تراکنش Reversal:</b> خطای «یک تراکنش اصلاحی (Reversal) خودش قابل اصلاح مجدد نیست.»</item>
/// <item><b>تراکنش از نوع Transfer:</b> خطای «اصلاح مستقیم تراکنش‌های انتقال بین انبار در این نسخه پشتیبانی نمی‌شود.»
/// (برای این مورد از <see cref="ReverseTransferCommand"/> استفاده کنید.)</item>
/// </list>
/// <para/>
/// <b>۶. تفاوت با <see cref="AdjustStockCommand"/>:</b>
/// <list type="bullet">
/// <item><see cref="AdjustStockCommand"/>: یک تنظیم دستی مستقل (بدون ارجاع به سند یا تراکنش دیگر).</item>
/// <item><see cref="ReverseStockMovementCommand"/>: یک برگشت دقیق که به یک تراکنش خاص
/// ارجاع می‌دهد و تاریخچهٔ اصلاح را ثبت می‌کند.</item>
/// </list>
/// </remarks>
public sealed record ReverseStockMovementCommand(
    /// <summary>
    /// شناسهٔ تراکنش اصلی (Original) که باید برگشت (Reversal) شود.
    /// </summary>
    Guid OriginalMovementId,

    /// <summary>
    /// دلیل انجام برگشت (اختیاری) — برای ثبت در تاریخچه و گزارش‌گیری.
    /// </summary>
    string? Reason
) : IRequest<Result>, ITransactionalRequest
{
    /// <summary>
    /// سطح ایزوله‌سازی درخواستی — طبق الگوی AdjustStock/TransferStock از
    /// <see cref="IsolationLevel.Serializable"/> استفاده می‌شود تا از
    /// Race Condition در عملیات Read-Modify-Write جلوگیری شود.
    /// </summary>
    public IsolationLevel DesiredIsolationLevel => IsolationLevel.Serializable;
}