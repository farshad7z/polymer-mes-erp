using System.Data;
using Erp.Application.Common.Behaviors;
using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Inventory.Stock.AdjustStock;

/// <summary>
/// Command برای تنظیم (افزایش یا کاهش) موجودی یک محصول در انبار مشخص.
/// </summary>
/// <remarks>
/// <para>
/// <b>دلیل پیاده‌سازی <see cref="ITransactionalRequest"/> با سطح ایزوله‌سازی
/// <see cref="IsolationLevel.Serializable"/>:</b>
/// این Command یک عملیات <b>«بخوان-سپس-بنویس» (Read-Modify-Write)</b> روی
/// موجودی مشترک است:
/// <list type="number">
/// <item>خواندن موجودی فعلی از پایگاه داده</item>
/// <item>اعمال تغییر (افزایش/کاهش) بر اساس منطق کسب‌وکار</item>
/// <item>نوشتن موجودی جدید در پایگاه داده</item>
/// </list>
/// در سناریوهای هم‌روند (Concurrent) که دو درخواست هم‌زمان روی یک محصول
/// اعمال می‌شوند، بدون سطح <c>Serializable</c> خطر <b>شرط تسابق (Race Condition)</b>
/// و خطای <b>گم‌شدن بروزرسانی (Lost Update)</b> وجود دارد. انتخاب این سطح
/// ایزوله‌سازی، تضمین می‌کند که تراکنش‌های هم‌روند به‌درستی سریالی‌سازی
/// (Serialized) شده و یکپارچگی داده‌های موجودی حفظ می‌شود.
/// </para>
/// <para>
/// <b>توجه به هزینهٔ عملکردی:</b>
/// سطح <c>Serializable</c> هزینهٔ قفل‌گذاری بالاتری نسبت به سطح پیش‌فرض
/// <see cref="IsolationLevel.ReadCommitted"/> دارد و تنها برای Commandهایی
/// که واقعاً به آن نیاز دارند (مانند این Command) باید استفاده شود.
/// سایر Commandهای پروژه که فاقد این الگوی حساس هستند، از مقدار پیش‌فرض
/// <c>ReadCommitted</c> استفاده می‌کنند (مطابق با پیاده‌سازی پیش‌فرض
/// در <see cref="ITransactionalRequest"/>).
/// </para>
/// </remarks>
public sealed record AdjustStockCommand(
    Guid ProductId,
    Guid WarehouseId,
    Guid? StorageLocationId,
    decimal Quantity,
    bool IsIncrease,
    string? Note
) : IRequest<Result>, ITransactionalRequest
{
    /// <summary>
    /// سطح ایزوله‌سازی درخواستی برای این Command.
    /// </summary>
    /// <value>
    /// همواره <see cref="IsolationLevel.Serializable"/> را بازمی‌گرداند تا
    /// از بروز شرط تسابق (Race Condition) در عملیات‌های هم‌روند روی موجودی
    /// جلوگیری شود.
    /// </value>
    public IsolationLevel DesiredIsolationLevel => IsolationLevel.Serializable;
}