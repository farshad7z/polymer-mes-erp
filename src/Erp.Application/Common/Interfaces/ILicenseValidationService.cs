namespace Erp.Application.Common.Interfaces;

/// <summary>خروجی یک تلاش اعمال لایسنس.</summary>
public sealed record LicenseApplicationResult(bool IsSuccess, string? ErrorMessage, string? ValidatedPlanName);

/// <summary>
/// مسئول هماهنگی کامل فرآیند اعمال یک فایل لایسنس — طبق سند ۱۴، این سرویس
/// تنها و یگانه راه مجاز برای فراخوانی Tenant.ChangeSubscriptionPlan است.
/// </summary>
/// <remarks>
/// چرا این Interface در Erp.Application تعریف شده (نه مستقیم پیاده‌سازی در
/// Handler): چون این منطق (اعتبارسنجی امضا + چک نصب + چک ساعت + به‌روزرسانی
/// پلن) به‌قدری حیاتی و چندمرحله‌ای است که باید یک‌بار، در یک نقطه‌ی متمرکز
/// نوشته شود — نه پخش‌شده داخل خود Handler که فردا اگر جای دیگری (مثلاً یک
/// Background Job برای چک دوره‌ای انقضا) هم به همین منطق نیاز داشت، مجبور
/// به کپی کد شود.
/// </remarks>
public interface ILicenseValidationService
{
    /// <summary>
    /// یک فایل لایسنس خام (متن JWT) را اعتبارسنجی و در صورت موفقیت، اعمال می‌کند.
    /// </summary>
    Task<LicenseApplicationResult> ApplyLicenseAsync(
        Guid tenantId, string rawLicenseToken, CancellationToken cancellationToken);
}