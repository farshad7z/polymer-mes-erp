using Erp.Domain.Common;

namespace Erp.Domain.Entities.Inventory;

/// <summary>
/// یک سطح قیمت (مثل «قیمت عمده»، «قیمت VIP») — طبق سند ۳، بخش ۳.
/// </summary>
public class PriceList : TenantEntity
{
    public string Name { get; private set; } = default!;

    /// <summary>
    /// دقیقاً یکی از PriceList های یک Tenant باید همیشه true باشد — این
    /// همان PriceListی است که برای مشتریانی که سطح قیمت اختصاصی ندارند
    /// استفاده می‌شود (طبق سند ۳، بخش ۳). enforce این «دقیقاً یکی» در سطح
    /// Handler انجام می‌شود، نه اینجا، چون نیاز به کوئری روی بقیه‌ی رکوردها دارد.
    /// </summary>
    public bool IsDefault { get; private set; }

    public bool IsActive { get; private set; }

    private PriceList() { }

    public static PriceList Create(string name, bool isDefault = false)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام سطح قیمت نمی‌تواند خالی باشد.", nameof(name));

        return new PriceList
        {
            Name = name,
            IsDefault = isDefault,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
    }
}