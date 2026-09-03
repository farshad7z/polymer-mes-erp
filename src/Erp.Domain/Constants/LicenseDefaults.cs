namespace Erp.Domain.Constants;

/// <summary>
/// مقادیر پیش‌فرض محدودیت‌های پلن Free — طبق سند ۱۴، برای شرکت‌هایی که هنوز
/// هیچ لایسنسی اعمال نکرده‌اند.
/// </summary>
/// <remarks>
/// چرا این عدد اینجا (نه Hardcode مستقیم در CreateUserHandler): طبق همان
/// اصل «منبع واحد حقیقت» که برای کلاس Permissions هم به‌کار رفت — اگر این
/// عدد در آینده (مثلاً در گزارش‌های مربوط به پلن Free، یا در پیام‌های
/// بازاریابی UI) در جای دیگری هم لازم شد، همه از همین یک نقطه می‌خوانند.
/// </remarks>
public static class LicenseDefaults
{
    /// <summary>حداکثر تعداد کاربر مجاز برای شرکتی که هنوز هیچ LicenseGrant موفقی نداشته (پلن Free ضمنی).</summary>
    public const int FreeMaxUsers = 5;
}