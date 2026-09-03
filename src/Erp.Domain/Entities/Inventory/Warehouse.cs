using Erp.Domain.Common;

namespace Erp.Domain.Entities.Inventory;

/// <summary>
/// یک انبار فیزیکی — طبق سند ۳، بخش ۳. این Entity منبع مستقیم Resource
/// Access Scoped (سند ۲، بخش ۷) است — یعنی هدف اصلی الگویی که در همان
/// سند به‌عنوان «فقط به این انبار دسترسی داشته باشد» معرفی شد.
/// </summary>
public class Warehouse : TenantEntity
{
    public string Name { get; private set; } = default!;

    /// <summary>کد کوتاه یکتا در سطح Tenant — برای مکاتبات و انتخاب سریع در فرم‌ها.</summary>
    public string Code { get; private set; } = default!;

    public string? Address { get; private set; }

    /// <summary>
    /// انبار پیش‌فرضی که فرم‌های جدید بدون انتخاب صریح پیشنهاد می‌دهند —
    /// تسریع ورود اطلاعات روزمره.
    /// </summary>
    public bool IsDefault { get; private set; }

    public bool IsActive { get; private set; }

    private Warehouse() { }

    public static Warehouse Create(string name, string code, string? address, bool isDefault = false)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام انبار نمی‌تواند خالی باشد.", nameof(name));

        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("کد انبار نمی‌تواند خالی باشد.", nameof(code));

        return new Warehouse
        {
            Name = name,
            Code = code,
            Address = address,
            IsDefault = isDefault,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
    }

    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        UpdatedAt = DateTime.UtcNow;
    }
}