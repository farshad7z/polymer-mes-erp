namespace Erp.Application.Common.Interfaces;

/// <summary>
/// نوع منبع Scoped قابل بررسی — طبق سند ۲، بخش ۷. یک Enum بسته و صریح
/// (نه رشته‌ی آزاد)، تا خطای تایپی در Handler ها امکان‌پذیر نباشد.
/// </summary>
public enum ResourceType
{
    Warehouse
    // آینده: Equipment (سند ۹)، CostCenter (سند ۴)، طبق همان الگوی تکرارشونده
}

/// <summary>
/// مسئول بررسی این‌که آیا کاربر جاری به یک منبع Scoped مشخص (مثل یک
/// انبار خاص) دسترسی دارد یا نه — طبق سند ۲، بخش ۷.۵.
/// </summary>
/// <remarks>
/// چرا این Interface (نه چک مستقیم دستی در هر Handler): طبق قانون کدنویسی
/// ثابت سند ۲ («هر Query/Command که روی یک منبع Scoped کار می‌کند، موظف
/// است از IResourceAccessChecker استفاده کند») — یک‌جا نوشته می‌شود، هر
/// جای دیگر (سند ۹ برای Equipment، سند ۴ برای CostCenter) بدون تکرار منطق
/// از همین Interface استفاده می‌کند.
/// </remarks>
public interface IResourceAccessChecker
{
    /// <returns>
    /// true اگر کاربر جاری اجازه‌ی دسترسی (با سطح درخواستی) به این منبع
    /// را دارد؛ false در غیر این صورت.
    /// </returns>
    Task<bool> HasAccessAsync(
        ResourceType resourceType, Guid resourceId, bool requireWriteAccess, CancellationToken cancellationToken = default);
}