using System.Data;

namespace Erp.Application.Common.Behaviors;

/// <summary>
/// اینترفیس نشانگر (Marker Interface) برای Commandهایی که نیاز به اجرا در
/// یک تراکنش دیتابیسی واحد و اتمیک (Atomic) دارند، همراه با قابلیت تعیین
/// سطح ایزوله‌سازی موردنیاز.
/// </summary>
/// <remarks>
/// <para>
/// <b>دلیل طراحی به‌صورت Marker Interface (بدون متد الزامی):</b>
/// این الگو به هر Command اجازه می‌دهد صراحتاً اعلام کند که عملیات آن
/// <b>چند مرحله‌ای</b> است و باید به‌صورت اتمیک اجرا شود. بدون این
/// علامت‌گذاری صریح، <c>TransactionBehavior</c> مجبور بود <b>همه</b>
/// Commandها (حتی Queryهای سادهٔ تک‌مرحله‌ای که هزینهٔ اضافهٔ یک تراکنش
/// دیتابیسی برایشان بی‌فایده است) را در تراکنش بپیچد که این امر باعث
/// افزایش بی‌دلیل قفل‌ها (Locks) و کاهش توان عملیاتی (Throughput) سیستم
/// می‌شد.
/// </para>
/// <para>
/// <b>دلیل افزودن ویژگی <see cref="DesiredIsolationLevel"/>:</b>
/// در طراحی اولیه، تمام Commandهای تراکنشی با سطح پیش‌فرض دیتابیس (معمولاً
/// <see cref="IsolationLevel.ReadCommitted"/>) اجرا می‌شدند. اما Commandهای
/// حساس به همروندی (Concurrent) مانند <c>AdjustStockCommand</c> یا
/// <c>TransferStockCommand</c> که شامل الگوی «بخوان-سپس-بنویس»
/// (Read-Modify-Write) روی موجودی مشترک هستند، برای جلوگیری از شرط تسابق
/// (Race Condition) نیاز به سطح <see cref="IsolationLevel.Serializable"/>
/// دارند. افزودن این ویژگی به اینترفیس، این امکان را فراهم می‌کند که هر
/// Command به‌صورت <b>آگاهانه و صریح</b> سطح ایزوله‌سازی موردنیاز خود را
/// اعلام کند.
/// </para>
/// <para>
/// <b>دلیل مقدار پیش‌فرض <see cref="IsolationLevel.ReadCommitted"/>:</b>
/// اکثر Commandهای پروژه (مانند <c>CreateRoleCommand</c>، <c>UpdateUserCommand</c>)
/// فاقد محاسبات «بخوان-سپس-بنویس» بر روی داده‌های مشترک هستند و اجرای آنها
/// با سطح <c>ReadCommitted</c> (که هزینهٔ قفل‌گذاری کمتری دارد) کاملاً امن و
/// بهینه است. انتخاب این مقدار به‌عنوان پیش‌فرض، مطابق با اصل <b>بهینه‌سازی
/// برای حالت غالب (Pareto Principle در عملکرد)</b> است و فقط Commandهایی که
/// واقعاً به آن نیاز دارند، با بازنویسی (Override) این ویژگی، هزینهٔ سنگین‌تر
/// قفل‌گذاری سطح <c>Serializable</c> را می‌پذیرند.
/// </para>
/// </remarks>
public interface ITransactionalRequest
{
    /// <summary>
    /// سطح ایزوله‌سازی دلبخواه (Desired) برای تراکنش این Command.
    /// </summary>
    /// <value>
    /// مقدار پیش‌فرض <see cref="IsolationLevel.ReadCommitted"/> است که برای
    /// اکثر سناریوهای نوشتاری غیرهم‌روند بهینه است. Commandهای حساس به همروندی
    /// باید این مقدار را با بازنویسی (Override) در کلاس پیاده‌ساز، به
    /// <see cref="IsolationLevel.Serializable"/> یا سطوح بالاتر تغییر دهند.
    /// </value>
    IsolationLevel DesiredIsolationLevel => IsolationLevel.ReadCommitted;
}