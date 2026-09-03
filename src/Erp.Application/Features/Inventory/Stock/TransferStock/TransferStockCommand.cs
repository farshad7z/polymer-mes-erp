using System.Data;
using Erp.Application.Common.Behaviors;
using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Inventory.Stock.TransferStock;

/// <summary>
/// Command برای انتقال موجودی یک محصول بین دو انبار (از مبدأ به مقصد).
/// </summary>
/// <remarks>
/// <para>
/// <b>دلیل پیاده‌سازی <see cref="ITransactionalRequest"/> با سطح ایزوله‌سازی
/// <see cref="IsolationLevel.Serializable"/>:</b>
/// این Command شامل یک عملیات <b>دو مرحله‌ای (Two-Phase Operation)</b> است:
/// <list type="number">
/// <item>کاهش موجودی از انبار مبدأ (Source Warehouse)</item>
/// <item>افزایش موجودی در انبار مقصد (Destination Warehouse)</item>
/// </list>
/// این دو عملیات باید به‌صورت <b>اتمیک (Atomic)</b> انجام شوند تا اگر یکی
/// از آنها شکست بخورد، هر دو بازگشت (Rollback) داده شوند و وضعیت موجودی
/// هیچ‌کدام از انبارها در حالت ناسازگار (Inconsistent) باقی نماند.
/// </para>
/// <para>
/// <b>دلیل سطح ایزوله‌سازی <c>Serializable</c> (نه پیش‌فرض <c>ReadCommitted</c>):</b>
/// در سناریوهای هم‌روند (Concurrent) که چندین عملیات انتقال یا تنظیم موجودی
/// هم‌زمان روی یک محصول انجام می‌شوند، خطر بروز <b>شرط تسابق (Race Condition)</b>
/// و خطای <b>گم‌شدن بروزرسانی (Lost Update)</b> وجود دارد. انتخاب سطح
/// <c>Serializable</c> تضمین می‌کند که:
/// <list type="bullet">
/// <item>خوانش‌های تکراری (Non-Repeatable Read) رخ ندهند</item>
/// <item>خطاهای Phantom Read جلوگیری شوند</item>
/// <item>تراکنش‌های هم‌روند به‌صورت کاملاً سریالی (Serialized) اجرا شوند</item>
/// </list>
/// این امر به‌ویژه در عملیات‌های حسابداری و موجودی که یکپارچگی داده‌ها
/// حیاتی است، ضروری می‌باشد.
/// </para>
/// <para>
/// <b>هزینهٔ عملکردی:</b>
/// سطح <c>Serializable</c> هزینهٔ قفل‌گذاری بالاتری نسبت به سطح پیش‌فرض
/// <see cref="IsolationLevel.ReadCommitted"/> دارد. به‌همین دلیل، این سطح
/// فقط برای Commandهایی که واقعاً به آن نیاز دارند (مانند انتقال موجودی
/// بین انبارها) استفاده می‌شود و سایر Commandهای پروژه از پیش‌فرض
/// <c>ReadCommitted</c> بهره‌مند می‌شوند.
/// </para>
/// </remarks>
public sealed record TransferStockCommand(
    Guid ProductId,
    Guid SourceWarehouseId,
    Guid DestinationWarehouseId,
    decimal Quantity,
    string? Note
) : IRequest<Result>, ITransactionalRequest
{
    /// <summary>
    /// سطح ایزوله‌سازی درخواستی برای این Command.
    /// </summary>
    /// <value>
    /// همواره <see cref="IsolationLevel.Serializable"/> را بازمی‌گرداند تا
    /// از بروز شرط تسابق (Race Condition) در عملیات هم‌روند انتقال موجودی
    /// جلوگیری شود.
    /// </value>
    public IsolationLevel DesiredIsolationLevel => IsolationLevel.Serializable;
}