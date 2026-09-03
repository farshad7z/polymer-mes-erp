using Erp.Domain.Common;

namespace Erp.Domain.Entities.Inventory;

/// <summary>
/// یک واحد اندازه‌گیری (کیلوگرم، عدد، کارتن، ...) — طبق سند ۳، بخش ۳.
/// </summary>
/// <remarks>
/// چرا TenantId اینجا Nullable است (خلاف تمام Entity های TenantEntity که
/// تا الان ساختیم، مثل User/Role): این تنها Entity این پروژه است که
/// عمداً از AuditableEntity (نه TenantEntity) ارث‌بری می‌کند و TenantId را
/// به‌عنوان یک فیلد Nullable دستی نگه می‌دارد — چون طبق سند ۳ (بخش ۳):
/// یک واحد می‌تواند سراسری (TenantId=null، مثل «کیلوگرم» که همه‌ی شرکت‌ها
/// مشترکاً استفاده می‌کنند) یا اختصاصی یک شرکت خاص باشد (TenantId مقداردار،
/// مثل «کارتن ۲۴تایی» که فقط برای یک شرکت خاص معنا دارد).
///
/// چرا این طراحی با فیلتر سراسری چندمستأجری ErpDbContext (که فقط روی
/// TenantEntity اعمال می‌شود) تداخل ندارد: چون این Entity از TenantEntity
/// ارث‌بری نمی‌کند، اصلاً وارد حلقه‌ی Reflection فیلتر Tenant نمی‌شود —
/// فقط فیلتر Soft Delete (از طریق AuditableEntity) رویش اعمال می‌شود. این
/// یعنی Query روی این جدول باید صریحاً هم واحدهای سراسری (TenantId==null)
/// هم واحدهای همین شرکت (TenantId==CurrentTenant) را با یک شرط OR دستی در
/// خود Handler بخواند — این مسئولیت هر Handler ای است که از این Entity
/// استفاده می‌کند (مثلاً هنگام نمایش لیست واحدها به کاربر برای انتخاب).
/// </remarks>
public class UnitOfMeasure : AuditableEntity, INullableTenantEntity
{
    /// <summary>
    /// شرکتی که این واحد به آن اختصاصی تعلق دارد. null یعنی واحد سراسری سیستمی.
    /// </summary>
    public Guid? TenantId { get; private set; }

    /// <summary>نام نمایشی («کیلوگرم»، «کارتن»).</summary>
    public string Name { get; private set; } = default!;

    /// <summary>نماد کوتاه («kg») برای نمایش فشرده در جداول و فرم‌ها.</summary>
    public string Symbol { get; private set; } = default!;

    /// <summary>
    /// دسته‌بندی فیزیکی این واحد — جلوگیری از تبدیل بی‌معنا (کیلوگرم به متر).
    /// </summary>
    public UnitType UnitType { get; private set; }

    private UnitOfMeasure() { }

    /// <summary>
    /// ساخت یک واحد سراسری (بدون تعلق به شرکت خاص) — معمولاً فقط توسط Seed اولیه سیستم استفاده می‌شود.
    /// </summary>
    public static UnitOfMeasure CreateGlobal(string name, string symbol, UnitType unitType)
    {
        return Create(tenantId: null, name, symbol, unitType);
    }

    /// <summary>
    /// ساخت یک واحد اختصاصی برای یک شرکت مشخص (مثلاً «کارتن ۲۴تایی» مخصوص شرکت X).
    /// </summary>
    public static UnitOfMeasure CreateForTenant(Guid tenantId, string name, string symbol, UnitType unitType)
    {
        return Create(tenantId, name, symbol, unitType);
    }

    private static UnitOfMeasure Create(Guid? tenantId, string name, string symbol, UnitType unitType)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام واحد نمی‌تواند خالی باشد.", nameof(name));

        if (string.IsNullOrWhiteSpace(symbol))
            throw new ArgumentException("نماد واحد نمی‌تواند خالی باشد.", nameof(symbol));

        return new UnitOfMeasure
        {
            TenantId = tenantId,
            Name = name,
            Symbol = symbol,
            UnitType = unitType,
            CreatedAt = DateTime.UtcNow
        };
    }
}