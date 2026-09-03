namespace Erp.Application.Common.Interfaces;

/// <summary>
/// مسئول استخراج TenantId کاربر جاری از منبع امن (JWT).
/// پیاده‌سازی واقعی در Erp.Infrastructure انجام می‌شود (طبق قانون رفرنس سند ۱، بخش ۳:
/// Application فقط به این Interface وابسته است، نه به جزئیات JWT/HttpContext).
/// </summary>
public interface ITenantProvider
{
    /// <summary>شناسه‌ی شرکت کاربر لاگین‌شده‌ی فعلی.</summary>
    Guid GetCurrentTenantId();
}