namespace Erp.Domain.Common;

/// <summary>
/// Marker Interface برای Entity هایی که TenantId شان Nullable است — یعنی
/// می‌توانند هم «سراسری» (TenantId=null) هم «اختصاصی یک شرکت» باشند.
/// </summary>
/// <remarks>
/// چرا این Interface لازم شد (اصلاح بررسی معماری Grok، این گفتگو):
/// UnitOfMeasure تنها Entity این پروژه است (طبق سند ۳) که این ویژگی دوگانه
/// را دارد. بدون این Interface، فیلتر سراسری چندمستأجری ErpDbContext
/// (که فقط TenantEntity را می‌شناسد) اصلاً این Entity را فیلتر نمی‌کرد —
/// یعنی هر Handler که واحدها را می‌خواند، مجبور بود دستی بنویسد
/// `Where(u => u.TenantId == null || u.TenantId == currentTenant)`؛
/// فراموش‌کردن این شرط حتی در یک Handler، یعنی نمایش واحدهای اختصاصی
/// شرکت‌های دیگر به کاربر — دقیقاً همان کلاس مشکلی که با فیلتر ترکیبی
/// TenantEntity (سند ۲) قبلاً حلش کردیم، حالا برای این حالت خاص هم حل می‌شود.
///
/// چرا Marker Interface جدا (نه اضافه‌کردن مستقیم به AuditableEntity):
/// این یک حالت نادر و استثنایی است (فقط UnitOfMeasure در حال حاضر)، نه یک
/// قانون عمومی؛ اگر این فیلد به AuditableEntity اضافه می‌شد، همه Entity
/// های دیگر (مثل Permission که TenantId اصلاً نباید داشته باشند) هم مجبور
/// به داشتن این فیلد بی‌معنا می‌شدند. این الگو برای هر Entity آینده‌ی
/// مشابه (سراسری/اختصاصی) هم قابل استفاده مجدد است.
/// </remarks>
public interface INullableTenantEntity
{
    Guid? TenantId { get; }
}