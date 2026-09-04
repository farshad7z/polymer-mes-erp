using System.Data;
using Erp.Application.Common.Behaviors;
using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Inventory.Stock.ReverseTransfer;

/// <summary>
/// درخواست اصلاح (Reversal) یک انتقال کامل بین دو انبار — طبق سند ۳،
/// بخش ۳، تکمیل محدودیت شناخته‌شده‌ی لاگ #۱۷.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۷.۳ (اصلاح تراکنش‌ها) و سند ۳، بخش ۳ (Immutable Ledger):</b></para>
/// <para><b>۱. سناریوی Business:</b></para>
/// کاربر با نقش Admin می‌خواهد یک انتقال اشتباه بین دو انبار را به‌طور کامل
/// برگشت (Reversal) کند. به‌جای تنظیم دستی جداگانه روی هر دو انبار، این
/// Command یک برگشت یکپارچه و اتمیک انجام می‌دهد که هر دو طرف انتقال
/// (مبدأ و مقصد) را به‌طور هم‌زمان اصلاح می‌کند.
/// <para/>
/// <b>۲. جریان منطقی (Business Logic) — اجرا شده در <see cref="ReverseTransferHandler"/>:</b>
/// <list type="number">
/// <item>تراکنش ورودی (هرکدام از TransferOut یا TransferIn) پیدا می‌شود.</item>
/// <item>جفت آن از طریق <see cref="StockMovement.RelatedMovementId"/> پیدا می‌شود.</item>
/// <item>بررسی می‌شود که هر دو تراکنش از نوع Transfer هستند و به هم متصل‌اند.</item>
/// <item>دسترسی نوشتن کاربر به هر دو انبار (مبدأ و مقصد) بررسی می‌شود.</item>
/// <item>بررسی می‌شود که این انتقال قبلاً برگشت نخورده باشد (جلوگیری از Reversal دوگانه).</item>
/// <item>موجودی هر دو انبار برای برگشت محاسبه می‌شود.</item>
/// <item>دو تراکنش جدید با جهت مخالف ثبت می‌شوند:
///   <list type="bullet">
///   <item>برای طرف TransferOut: یک <see cref="MovementType.TransferIn"/> با <see cref="ReferenceType.Reversal"/></item>
///   <item>برای طرف TransferIn: یک <see cref="MovementType.TransferOut"/> با <see cref="ReferenceType.Reversal"/></item>
///   </list>
/// </item>
/// <item>هر دو تراکنش در یک <see cref="SaveChangesAsync"/> واحد ذخیره می‌شوند (اتمی بودن).</item>
/// </list>
/// <para/>
/// <b>۳. چرا ورودی این Command، شناسهٔ <b>یکی</b> از دو طرف Transfer است (نه هر دو جدا)؟</b>
/// از روی هرکدام (چه TransferOut چه TransferIn)، طرف مقابلش با <c>RelatedMovementId</c>
/// قابل پیدا کردن است — این یعنی کاربر (از UI StockHistoryDialog) فقط باید روی <b>یک</b>
/// ردیف کلیک کند، نه هر دو را جداگانه پیدا کند. این طراحی تجربهٔ کاربری را بهبود می‌بخشد
/// و از سردرگمی کاربر جلوگیری می‌کند.
/// <para/>
/// <b>۴. امنیت و مجوزها (طبق سند ۳، بخش ۸.۳ و سند ۲، بخش ۷):</b>
/// <list type="bullet">
/// <item>این عملیات نیاز به مجوز <c>Permissions.Inventory.Stock_Reverse</c> دارد
/// و فقط برای کاربران با نقش Admin یا ارشد قابل‌دسترس است.</item>
/// <item>کاربر باید به <b>هر دو</b> انبار (مبدأ و مقصد) دسترسی نوشتن داشته باشد
/// (بررسی با <see cref="IResourceAccessChecker"/> در Handler).</item>
/// <item>Tenant Isolation توسط Global Query Filter تضمین می‌شود.</item>
/// </list>
/// <para/>
/// <b>۵. کنترل هم‌روندی (Concurrency):</b>
/// این Command پیاده‌ساز <see cref="ITransactionalRequest"/> است و سطح ایزوله‌سازی
/// <see cref="IsolationLevel.Serializable"/> را درخواست می‌کند (همانند سایر
/// Commandهای موجودی). دلیل:
/// <list type="bullet">
/// <item>این عملیات شامل <b>خواندن موجودی فعلی</b> (برای تأیید کفایت) و <b>نوشتن دو تراکنش جدید</b> است.</item>
/// <item>در صورت هم‌روندی (دو کاربر هم‌زمان روی یک انتقال)، خطر <b>Race Condition</b> وجود دارد.</item>
/// <item>سطح Serializable از طریق مکانیزم Optimistic Concurrency در PostgreSQL، از ثبت تراکنش‌های ناسازگار جلوگیری می‌کند.</item>
/// <item>در صورت بروز خطای <c>serialization_failure</c>، <see cref="TransactionBehavior{TRequest,TResponse}"/>
/// به‌طور خودکار Retry (حداکثر ۳ بار) انجام می‌دهد.</item>
/// </list>
/// <para/>
/// <b>۶. Edge Cases پوشش‌داده‌شده:</b>
/// <list type="bullet">
/// <item><b>تراکنش ورودی وجود ندارد:</b> خطای «تراکنش انتقال مورد نظر یافت نشد.»</item>
/// <item><b>تراکنش از نوع Transfer نیست:</b> خطای «این تراکنش بخشی از یک انتقال بین انبار نیست.»</item>
/// <item><b>طرف مقابل یافت نشد:</b> خطای «طرف مقابل این انتقال یافت نشد — داده ناسازگار است.»</item>
/// <item><b>طرف مقابل از نوع Transfer نیست:</b> خطای «طرف مقابل این انتقال از نوع Transfer نیست — داده ناسازگار است.»</item>
/// <item><b>عدم دسترسی به مبدأ یا مقصد:</b> خطاهای دسترسی مربوطه.</item>
/// <item><b>انتقال قبلاً برگشت خورده:</b> خطای «این انتقال قبلاً اصلاح (Reverse) شده است.»</item>
/// <item><b>موجودی ناکافی در مقصد:</b> خطای «موجودی انبار مقصد کافی برای اصلاح این انتقال نیست...»</item>
/// <item><b>Race Condition:</b> با <see cref="IsolationLevel.Serializable"/> و Retry مدیریت می‌شود.</item>
/// </list>
/// <para/>
/// <b>۷. تفاوت با <see cref="ReverseStockMovementCommand"/>:</b>
/// <list type="bullet">
/// <item><see cref="ReverseStockMovementCommand"/>: برگشت یک تراکنش ساده (In/Out/Adjustment) روی یک انبار.</item>
/// <item><see cref="ReverseTransferCommand"/>: برگشت کامل یک انتقال (دو طرفه) بین دو انبار.</item>
/// </list>
/// <para/>
/// <b>۸. نکتهٔ معماری (طراحی Id در <see cref="AuditableEntity"/>):</b>
/// طبق طراحی پایهٔ پروژه، فیلد <c>Id</c> در <see cref="AuditableEntity"/> با استفاده از
/// <c>Guid.NewGuid()</c> در Property Initializer مقداردهی می‌شود. این یعنی بلافاصله
/// پس از فراخوانی <see cref="StockMovement.Create"/> برای تراکنش‌های اصلاحی، شناسه‌ها
/// در حافظه (In-Memory) در دسترس هستند و نیازی به ذخیره‌سازی در دیتابیس برای تولید
/// آن‌ها وجود ندارد. بنابراین نیازی به <c>SaveChangesAsync</c> میانی نیست و هر دو
/// تراکنش در یک رفت‌وبرگشت واحد ذخیره می‌شوند.
/// </remarks>
public sealed record ReverseTransferCommand(
    /// <summary>
    /// شناسهٔ هرکدام از دو طرف انتقال (TransferOut یا TransferIn).
    /// طرف مقابل با <see cref="StockMovement.RelatedMovementId"/> پیدا می‌شود.
    /// </summary>
    /// <remarks>
    /// کاربر از طریق UI (StockHistoryDialog) روی یک ردیف کلیک می‌کند
    /// و این شناسه به Command ارسال می‌شود. Handler به‌طور خودکار
    /// طرف مقابل را پیدا می‌کند.
    /// </remarks>
    Guid AnyMovementIdFromTheTransferPair,

    /// <summary>
    /// دلیل انجام برگشت (اختیاری) — برای ثبت در تاریخچه و گزارش‌گیری.
    /// </summary>
    /// <remarks>
    /// <para>این فیلد اختیاری است و کاربر می‌تواند برای شفاف‌سازی عملیات،
    /// توضیحی وارد کند (مانند «اشتباه در مقدار انتقال» یا «انتقال به انبار اشتباه»).</para>
    /// <para>حداکثر طول ۵۰۰ کاراکتر در <see cref="ReverseTransferValidator"/> بررسی می‌شود.</para>
    /// </remarks>
    string? Reason
) : IRequest<Result>, ITransactionalRequest
{
    /// <summary>
    /// سطح ایزوله‌سازی درخواستی — طبق الگوی سایر Commandهای موجودی از
    /// <see cref="IsolationLevel.Serializable"/> استفاده می‌شود تا از
    /// Race Condition در عملیات Read-Modify-Write روی هر دو انبار جلوگیری شود.
    /// </summary>
    /// <remarks>
    /// <para>دلیل انتخاب Serializable به‌جای ReadCommitted:</para>
    /// <list type="bullet">
    /// <item>این عملیات شامل خواندن موجودی (برای تأیید کفایت) و سپس نوشتن است.</item>
    /// <item>در صورت هم‌روندی، ممکن است دو کاربر هم‌زمان روی یک انتقال کار کنند.</item>
    /// <item>Serializable با مکانیزم Optimistic Concurrency در PostgreSQL،
    /// از ثبت تراکنش‌های ناسازگار جلوگیری می‌کند.</item>
    /// </list>
    /// </remarks>
    public IsolationLevel DesiredIsolationLevel => IsolationLevel.Serializable;
}