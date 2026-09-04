using System.Data;
using Erp.Application.Common.Behaviors;
using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Inventory.Stock.TransferStock;

/// <summary>
/// درخواست انتقال موجودی بین دو انبار (مبدأ و مقصد) — طبق سند ۳، بخش ۷.۵.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۷.۵ (انتقال موجودی) و سند ۳، بخش ۳ (Immutable Ledger):</b></para>
/// <para><b>۱. سناریوی Business:</b></para>
/// کاربر نیاز به جابه‌جایی موجودی یک کالا از یک انبار به انبار دیگر دارد.
/// این عملیات در شرایط زیر کاربرد دارد:
/// <list type="bullet">
/// <item>تأمین موجودی انبار فروشگاهی از انبار مرکزی</item>
/// <item>انتقال مواد اولیه به خط تولید</item>
/// <item>انتقال کالاهای معیوب به انبار ضایعات</item>
/// <item>توزیع موجودی بین انبارهای مختلف شرکت</item>
/// </list>
/// <para/>
/// <b>۲. جریان منطقی (Business Logic):</b>
/// <list type="number">
/// <item>بررسی دسترسی نوشتن کاربر به انبار مبدأ (<see cref="IResourceAccessChecker"/>)</item>
/// <item>بررسی دسترسی نوشتن کاربر به انبار مقصد</item>
/// <item>محاسبهٔ موجودی فعلی انبار مبدأ با استفاده از <see cref="StockLevelCalculator"/></item>
/// <item>بررسی کفایت موجودی در مبدأ (موجودی ≥ مقدار درخواستی)</item>
/// <item>ایجاد دو رکورد <see cref="StockMovement"/>:
///   <list type="bullet">
///   <item><b>TransferOut:</b> خروج از انبار مبدأ با <see cref="MovementType.TransferOut"/></item>
///   <item><b>TransferIn:</b> ورود به انبار مقصد با <see cref="MovementType.TransferIn"/></item>
///   </list>
/// </item>
/// <item>اتصال دو تراکنش از طریق <c>RelatedMovementId</c> (ارجاع TransferIn به TransferOut)</item>
/// <item>ذخیرهٔ هر دو رکورد در یک <see cref="SaveChangesAsync"/> واحد (اتمی بودن)</item>
/// </list>
/// <para/>
/// <b>۳. اتمی بودن (Atomicity):</b>
/// این عملیات از نوع <b>Read-Modify-Write</b> است و به‌صورت اتمیک انجام می‌شود.
/// یعنی هر دو تراکنش (TransferOut و TransferIn) یا با هم موفق می‌شوند یا با هم شکست می‌خورند.
/// این کار با قرار دادن هر دو در یک تراکنش دیتابیسی واحد تضمین می‌شود.
/// <para/>
/// <b>۴. کنترل هم‌روندی (Concurrency):</b>
/// این Command پیاده‌ساز <see cref="ITransactionalRequest"/> است و سطح ایزوله‌سازی
/// <see cref="IsolationLevel.Serializable"/> را درخواست می‌کند. دلیل:
/// <list type="bullet">
/// <item>این عملیات شامل <b>خواندن موجودی فعلی</b> (برای تأیید کفایت) و <b>نوشتن تراکنش‌های جدید</b> است.</item>
/// <item>در صورت هم‌روندی (دو کاربر هم‌زمان روی یک کالا و انبار)، خطر <b>Race Condition</b> وجود دارد.</item>
/// <item>سطح Serializable از طریق مکانیزم Optimistic Concurrency در PostgreSQL، از ثبت تراکنش‌های ناسازگار جلوگیری می‌کند.</item>
/// <item>در صورت بروز خطای <c>serialization_failure</c>، <see cref="TransactionBehavior{TRequest,TResponse}"/>
/// به‌طور خودکار Retry (حداکثر ۳ بار) انجام می‌دهد.</item>
/// </list>
/// <para/>
/// <b>۵. مجوزها و امنیت (طبق سند ۳، بخش ۸.۲ و ۸.۳):</b>
/// <list type="bullet">
/// <item>این عملیات نیاز به مجوز <c>Permissions.Inventory.Stock_Transfer</c> دارد.</item>
/// <item>کاربر باید به <b>هر دو انبار</b> (مبدأ و مقصد) دسترسی نوشتن داشته باشد
/// (بررسی با <see cref="IResourceAccessChecker"/> در Handler).</item>
/// <item>Tenant Isolation توسط Global Query Filter تضمین می‌شود.</item>
/// </list>
/// <para/>
/// <b>۶. Edge Cases پوشش‌داده‌شده:</b>
/// <list type="bullet">
/// <item><b>موجودی ناکافی در مبدأ:</b> عملیات با پیام «موجودی انبار مبدا کافی نیست...» شکست می‌خورد.</item>
/// <item><b>عدم دسترسی به مبدأ یا مقصد:</b> عملیات با پیام «شما به انبار مبدا دسترسی ندارید.» شکست می‌خورد.</item>
/// <item><b>کالا وجود ندارد:</b> عملیات با پیام «کالای مورد نظر یافت نشد.» شکست می‌خورد.</item>
/// <item><b>مقدار نامعتبر (≤ ۰):</b> توسط <see cref="StockMovement.Create"/> با <see cref="ArgumentException"/> رد می‌شود.</item>
/// <item><b>انتقال به انبار مقصدی که خودش است:</b> اعتبارسنجی در Handler یا Validator بررسی می‌شود.</item>
/// <item><b>Race Condition:</b> با <see cref="IsolationLevel.Serializable"/> و Retry مدیریت می‌شود.</item>
/// </list>
/// <para/>
/// <b>۷. تفاوت با <see cref="AdjustStockCommand"/>:</b>
/// <list type="bullet">
/// <item><see cref="AdjustStockCommand"/>: یک تنظیم دستی مستقل روی یک انبار (بدون جابه‌جایی).</item>
/// <item><see cref="TransferStockCommand"/>: جابه‌جایی موجودی بین دو انبار (دو تراکنش وابسته).</item>
/// </list>
/// <para/>
/// <b>۸. نکتهٔ معماری (طراحی Id در <see cref="AuditableEntity"/>):</b>
/// طبق طراحی پایهٔ پروژه، فیلد <c>Id</c> در <see cref="AuditableEntity"/> با استفاده از
/// <c>Guid.NewGuid()</c> در Property Initializer مقداردهی می‌شود. این یعنی بلافاصله پس از
/// فراخوانی <see cref="StockMovement.Create"/>، شناسه (Id) در حافظه (In-Memory) در دسترس است
/// و نیازی به ذخیره‌سازی در دیتابیس برای تولید آن وجود ندارد. بنابراین می‌توان <c>transferOut.Id</c>
/// را مستقیماً به <c>transferIn</c> به‌عنوان <c>relatedMovementId</c> نسبت داد، بدون نیاز
/// به یک Round-trip میانی به دیتابیس.
/// </remarks>
public sealed record TransferStockCommand(
    /// <summary>
    /// شناسهٔ کالایی که قرار است بین انبارها منتقل شود.
    /// </summary>
    Guid ProductId,

    /// <summary>
    /// شناسهٔ انبار مبدأ — کالا از این انبار خارج می‌شود.
    /// </summary>
    Guid SourceWarehouseId,

    /// <summary>
    /// شناسهٔ انبار مقصد — کالا به این انبار وارد می‌شود.
    /// </summary>
    Guid DestinationWarehouseId,

    /// <summary>
    /// مقدار انتقال (بر اساس واحد پایهٔ کالا) — باید بزرگ‌تر از صفر باشد.
    /// </summary>
    decimal Quantity,

    /// <summary>
    /// یادداشت اختیاری برای ثبت توضیحات تکمیلی.
    /// </summary>
    string? Note
) : IRequest<Result>, ITransactionalRequest
{
    /// <summary>
    /// سطح ایزوله‌سازی درخواستی — طبق الگوی سایر Commandهای موجودی از
    /// <see cref="IsolationLevel.Serializable"/> استفاده می‌شود تا از
    /// Race Condition در عملیات Read-Modify-Write جلوگیری شود.
    /// </summary>
    public IsolationLevel DesiredIsolationLevel => IsolationLevel.Serializable;
}