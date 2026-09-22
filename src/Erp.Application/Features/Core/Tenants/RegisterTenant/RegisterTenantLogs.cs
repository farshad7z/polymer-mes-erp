using Microsoft.Extensions.Logging;

namespace Erp.Application.Features.Core.Tenants.RegisterTenant;

/// <summary>
/// کلاس متمرکز برای Logger Messages مربوط به <see cref="RegisterTenantHandler"/>.
/// </summary>
/// <remarks>
/// <para><b>چرا این کلاس جدا (نه داخل Handler):</b></para>
/// ۱. <c>[LoggerMessage]</c> Source Generator با Primary Constructor ها در
///    نسخه‌های فعلی به‌درستی کار نمی‌کند. جداسازی به یک کلاس static، این
///    مشکل را کاملاً حل می‌کند.
/// ۲. الگوهای Log متمرکز و قابل‌جستجو می‌شوند.
/// ۳. هشدار CA1848 کاملاً رفع می‌شود (آرگومان‌ها فقط در زمان فعال بودن Log ارزیابی می‌شوند).
/// </remarks>
internal static partial class RegisterTenantLogs
{
    [LoggerMessage(
        EventId = 1001,
        Level = LogLevel.Warning,
        Message = "تلاش برای ثبت‌نام مجدد در سیستمی که قبلاً راه‌اندازی شده است. Subdomain: {Subdomain}")]
    public static partial void RegisterAttemptOnInitializedSystem(ILogger logger, string subdomain);

    [LoggerMessage(
        EventId = 1002,
        Level = LogLevel.Warning,
        Message = "تلاش برای ثبت‌نام با زیردامنه‌ی تکراری: {Subdomain}")]
    public static partial void DuplicateSubdomainAttempt(ILogger logger, string subdomain);

    [LoggerMessage(
        EventId = 1003,
        Level = LogLevel.Warning,
        Message = "هیچ Permissionی در سیستم Seed نشده است! Admin بدون دسترسی ساخته می‌شود. TenantId: {TenantId}")]
    public static partial void NoPermissionsSeeded(ILogger logger, Guid tenantId);

    [LoggerMessage(
        EventId = 1004,
        Level = LogLevel.Error,
        Message = "خطا در هش کردن رمز عبور برای کاربر Admin: {Username}")]
    public static partial void PasswordHashFailed(ILogger logger, Exception ex, string username);

    [LoggerMessage(
        EventId = 1005,
        Level = LogLevel.Error,
        Message = "خطا در تولید توکن برای کاربر Admin: {UserId}")]
    public static partial void TokenGenerationFailed(ILogger logger, Exception ex, Guid userId);

    [LoggerMessage(
        EventId = 1006,
        Level = LogLevel.Warning,
        Message = "خطای یکتایی در هنگام ثبت‌نام (Race Condition). Subdomain: {Subdomain}")]
    public static partial void RaceConditionOnSubdomain(ILogger logger, Exception ex, string subdomain);

    [LoggerMessage(
        EventId = 1007,
        Level = LogLevel.Information,
        Message = "ثبت‌نام اولین شرکت با موفقیت انجام شد. TenantId: {TenantId}, UserId: {UserId}, Subdomain: {Subdomain}")]
    public static partial void RegistrationSucceeded(ILogger logger, Guid tenantId, Guid userId, string subdomain);
}