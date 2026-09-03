using Erp.Domain.Common;

namespace Erp.Domain.Entities.Core;

/// <summary>نوع دقیق تغییری که رخ داده — طبق سند ۲ (بخش ۵).</summary>
public enum AuditAction
{
    Create,
    Update,
    Delete,
    Deactivate
}

/// <summary>
/// یک رکورد تاریخچه‌ی حسابرسی — «چه کسی، چه زمانی، چه چیزی را تغییر داد».
/// </summary>
/// <remarks>
/// چرا این جدا از فیلدهای CreatedByUserId/UpdatedByUserId روی خود
/// AuditableEntity است: آن فیلدها فقط «آخرین» تغییر را نشان می‌دهند؛ این
/// Entity تاریخچه‌ی کامل و چندباره‌ی تمام تغییرات یک رکورد را نگه می‌دارد،
/// شامل مقدار قبل و بعد از هر تغییر (OldValuesJson/NewValuesJson) — که برای
/// حسابرسی واقعی («دقیقاً چه فیلدی از چه مقداری به چه مقداری تغییر کرد») حیاتی است.
///
/// چرا این پر نمی‌شود دستی در هر Handler، بلکه توسط یک SaveChangesInterceptor
/// سراسری (سند ۲، بخش ۸، مرحله ۷): اگر دستی بود، فراموش کردنش در حتی یک
/// Handler یعنی یک نقطه‌کور در تاریخچه؛ Interceptor سراسری این تضمین را در
/// سطح زیرساخت می‌گذارد، نه وابسته به حافظه‌ی هر توسعه‌دهنده.
/// </remarks>
public class AuditLog : TenantEntity
{
    /// <summary>Nullable چون بعضی عملیات سیستمی (Seed، Background Job) بدون یک کاربر انسانی مشخص انجام می‌شوند.</summary>
    public Guid? UserId { get; private set; }

    /// <summary>نوع رکوردی که تغییر کرده (مثلاً «Product») — برای فیلتر و جست‌وجوی تاریخچه بر اساس نوع داده.</summary>
    public string EntityName { get; private set; } = default!;

    /// <summary>شناسه‌ی دقیق رکورد تغییریافته — برای دیدن کل تاریخچه‌ی یک رکورد خاص.</summary>
    public Guid EntityId { get; private set; }

    public AuditAction Action { get; private set; }

    /// <summary>حالت قبل از تغییر، به‌صورت JSON — بدون این، فقط می‌دانیم «چیزی عوض شد»، نه «چه چیزی به چه چیزی».</summary>
    public string? OldValuesJson { get; private set; }

    /// <summary>حالت بعد از تغییر، به‌صورت JSON.</summary>
    public string? NewValuesJson { get; private set; }

    /// <summary>زمان دقیق رویداد — برای بازسازی توالی زمانی در یک بررسی حسابرسی.</summary>
    public DateTime Timestamp { get; private set; }

    private AuditLog() { }

    public static AuditLog Create(
        Guid? userId, string entityName, Guid entityId, AuditAction action,
        string? oldValuesJson, string? newValuesJson)
    {
        return new AuditLog
        {
            UserId = userId,
            EntityName = entityName,
            EntityId = entityId,
            Action = action,
            OldValuesJson = oldValuesJson,
            NewValuesJson = newValuesJson,
            Timestamp = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        };
    }
}