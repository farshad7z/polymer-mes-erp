using System.Data;
using Microsoft.EntityFrameworkCore.Storage;

namespace Erp.Application.Common.Interfaces;

/// <summary>
/// مدیریت متمرکز تراکنش‌های پیشرفتهٔ دیتابیس با قابلیت تنظیم سطح ایزوله‌سازی.
/// </summary>
/// <remarks>
/// <para>
/// <b>دلیل جداسازی این اینترفیس از <see cref="IApplicationDbContext"/>:</b>
/// طبق طراحی <b>سند شماره ۲</b>، <see cref="IApplicationDbContext"/> صرفاً
/// مسئول تعریف <c>DbSet</c>ها و متد <c>SaveChangesAsync</c> است. مدیریت چرخه‌ی
/// حیات تراکنش‌ها (شروع، کامیت و بازگشت) یک وظیفهٔ تخصصی‌تر محسوب می‌شود که
/// صرفاً در لایه‌ی <c>TransactionBehavior</c> (یا خدمات سطح‌بالا) استفاده می‌شود
/// و نباید در اختیار تمامی <c>CommandHandler</c>های عادی قرار گیرد تا از نقض
/// اصل Single Responsibility Prevention (SRP) در لایه‌های پایگاه داده جلوگیری شود.
/// </para>
/// <para>
/// <b>دلیل اضافه شدن پارامتر <see cref="IsolationLevel"/> (مطابق با بازبینی معماری):</b>
/// در سناریوهای هم‌روند (Concurrent) مانند تنظیم موجودی انبار (<c>AdjustStockCommand</c>)،
/// خطر بروز <b>شرط تسابق (Race Condition)</b> و خطای <b>گم‌شدن بروزرسانی</b>
/// (<c>Lost Update</c>) وجود دارد. با اضافه شدن این پارامتر، Commandهای حساس
/// می‌توانند سطح <see cref="IsolationLevel.Serializable"/> را درخواست کنند
/// (که تضمین‌کنندهٔ صحت داده در سند ۲ است)، درحالی‌که سایر عملیات‌های سبک‌تر
/// همچنان از سطح پیش‌فرض <see cref="IsolationLevel.ReadCommitted"/> استفاده
/// می‌کنند تا <b>هزینهٔ قفل‌گذاری (Lock Overhead)</b> بهینه باقی بماند.
/// </para>
/// </remarks>
public interface IUnitOfWork
{
    /// <summary>
    /// یک تراکنش جدید را روی Context جاری با سطح ایزوله‌سازی مشخص آغاز می‌کند.
    /// </summary>
    /// <param name="isolationLevel">
    /// سطح ایزوله‌سازی مدنظر برای تراکنش.
    /// <list type="bullet">
    /// <item><description>
    /// <see cref="IsolationLevel.ReadCommitted"/>: گزینهٔ بهینه برای اکثر کوئری‌های
    /// خواندنی و عملیات‌های معمول (پیشنهادی برای عملکرد بالا، مطابق با سناریوهای
    /// معمول سند ۲).
    /// </description></item>
    /// <item><description>
    /// <see cref="IsolationLevel.Serializable"/>: گزینهٔ امن برای سناریوهای
    /// نوشتاری حساس که نیاز به جلوگیری از <c>Phantom Read</c> و <c>Non-Repeatable Read</c>
    /// دارند (هزینهٔ قفل‌گذاری بالاتر، ولی مطابق با الزامات صحت داده در انبار).
    /// </description></item>
    /// </list>
    /// </param>
    /// <param name="cancellationToken">
    /// توکن لغو عملیات (جهت قطع فرایند آغاز تراکنش در صورت نیاز).
    /// </param>
    /// <returns>
    /// نمونه‌ای از <see cref="IDbContextTransaction"/> که نمایندهٔ تراکنش جاری است.
    /// جهت کامیت یا بازگشت (Rollback) تراکنش از متدهای متناظر آن استفاده کنید.
    /// </returns>
    /// <example>
    /// استفاده در یک سناریوی حساس به همروندی (مطابق با دستورالعمل سند ۲ برای AdjustStock):
    /// <code>
    /// await using var transaction = await _unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
    /// await _stockRepository.DecrementAsync(productId, quantity, cancellationToken);
    /// await _unitOfWork.SaveChangesAsync(cancellationToken);
    /// await transaction.CommitAsync(cancellationToken);
    /// </code>
    /// </example>
    Task<IDbContextTransaction> BeginTransactionAsync(
        IsolationLevel isolationLevel,
        CancellationToken cancellationToken = default);
}