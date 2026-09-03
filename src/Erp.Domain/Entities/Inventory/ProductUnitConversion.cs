using Erp.Domain.Common;

namespace Erp.Domain.Entities.Inventory;

/// <summary>
/// ضریب تبدیل یک واحد فرعی به واحد پایه‌ی یک کالا — طبق سند ۳، بخش ۴.
/// </summary>
/// <remarks>
/// چرا این Entity به‌جای فیلد ساده روی خود Product است: یک کالا می‌تواند
/// چندین واحد فرعی مختلف داشته باشد هم‌زمان (مثلاً هم «کارتن» هم «پالت»)،
/// هرکدام با ضریب تبدیل متفاوت به واحد پایه.
///
/// چرا IsDefaultForPurchase/IsDefaultForSale هر دو روی یک رکورد قابل true
/// بودن هستند (نه یک Enum انحصاری): چون این دو مستقل از هم‌اند — مثلاً
/// واحد پیش‌فرض خرید می‌تواند «کارتن» باشد ولی واحد پیش‌فرض فروش «عدد»؛ اگر
/// هر دو True روی یک رکورد باشند هم مشکلی نیست (یعنی همان واحد، هم برای
/// خرید هم فروش پیش‌فرض است).
/// </remarks>
public class ProductUnitConversion : TenantEntity
{
    public Guid ProductId { get; private set; }
    public Guid UnitOfMeasureId { get; private set; }

    /// <summary>ضریب تبدیل به واحد پایه — قلب کل سیستم تبدیل واحد.</summary>
    public decimal ConversionFactor { get; private set; }

    public bool IsDefaultForPurchase { get; private set; }
    public bool IsDefaultForSale { get; private set; }

    private ProductUnitConversion() { }

    /// <param name="conversionFactor">باید بزرگ‌تر از صفر باشد — یک ضریب صفر یا منفی از نظر ریاضی بی‌معناست.</param>
    public static ProductUnitConversion Create(
        Guid productId, Guid unitOfMeasureId, decimal conversionFactor,
        bool isDefaultForPurchase, bool isDefaultForSale)
    {
        if (conversionFactor <= 0)
            throw new ArgumentException("ضریب تبدیل باید بزرگ‌تر از صفر باشد.", nameof(conversionFactor));

        return new ProductUnitConversion
        {
            ProductId = productId,
            UnitOfMeasureId = unitOfMeasureId,
            ConversionFactor = conversionFactor,
            IsDefaultForPurchase = isDefaultForPurchase,
            IsDefaultForSale = isDefaultForSale,
            CreatedAt = DateTime.UtcNow
        };
    }
}