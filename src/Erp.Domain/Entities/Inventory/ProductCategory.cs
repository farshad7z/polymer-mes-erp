using Erp.Domain.Common;

namespace Erp.Domain.Entities.Inventory;

/// <summary>
/// یک دسته‌بندی کالا (مثل «مواد اولیه پلیمری»، «قطعات یدکی») — طبق سند ۳، بخش ۳.
/// </summary>
/// <remarks>
/// چرا TenantEntity (نه AuditableEntity مثل UnitOfMeasure): برخلاف واحد
/// اندازه‌گیری که می‌تواند سراسری باشد، دسته‌بندی کالا همیشه اختصاصی هر
/// شرکت است (طبق سند ۳) — هر شرکت طبقه‌بندی متفاوتی از کالاهای خودش دارد،
/// هیچ دسته‌بندی «سراسری مشترک بین همه شرکت‌ها» معنا ندارد.
/// </remarks>
public class ProductCategory : TenantEntity
{
    public string Name { get; private set; } = default!;

    /// <summary>
    /// دسته‌ی والد برای ساختار درختی — اختیاری، چون شرکت‌های کوچک‌تر ممکن
    /// است فقط یک سطح ساده بخواهند.
    /// </summary>
    public Guid? ParentCategoryId { get; private set; }

    private ProductCategory() { }

    public static ProductCategory Create(string name, Guid? parentCategoryId = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام دسته‌بندی نمی‌تواند خالی باشد.", nameof(name));

        return new ProductCategory
        {
            Name = name,
            ParentCategoryId = parentCategoryId,
            CreatedAt = DateTime.UtcNow
        };
    }
}