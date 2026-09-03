namespace Erp.Application.Common.Exceptions;

/// <summary>
/// وقتی کاربر تلاش می‌کند از یک قابلیتی استفاده کند که پلن اشتراک فعلی
/// شرکتش پشتیبانی نمی‌کند — طبق سند ۱۴ (بخش ۷).
/// استثنایی که وقتی پلن اشتراک فعلی Tenant برای اجرای یک عملیات کافی نباشد، پرتاب می‌شود.
/// </summary>
/// <remarks>
/// 🎯 سناریو: کاربری با پلن Basic سعی می‌کند از قابلیت «گزارش BI پیشرفته» (Enterprise) استفاده کند.
/// LicenseEnforcementBehavior این Exception را پرتاب می‌کند.
/// GlobalExceptionHandler آن را گرفته و پاسخ HTTP 402 (Payment Required) برمی‌گرداند.
/// کلاینت (Blazor) این کد را می‌بیند و پیام «لطفاً پلن خود را ارتقا دهید» نمایش می‌دهد.
///
/// چرا Exception (نه Result.Failure):
/// چون این یک خطای «سیستمی-امنیتی» است (کاربر اصلاً نباید به این نقطه از کد برسد)،
/// نه یک خطای بیزینسی قابل‌پیش‌بینی. استفاده از Exception باعث می‌شود Handler اصلاً
/// اجرا نشود و جریان کار فوراً قطع شود.
/// </remarks>
public sealed class PlanRestrictionException(string message) : Exception(message);