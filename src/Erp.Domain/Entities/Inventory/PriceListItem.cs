using Erp.Domain.Common;
using Erp.Domain.ValueObjects;

namespace Erp.Domain.Entities.Inventory;

/// <summary>
/// قیمت یک کالای مشخص، در یک واحد مشخص، در یک سطح قیمت مشخص — طبق سند ۳،
/// بخش ۳. یکتایی ترکیب (PriceListId, ProductId, UnitOfMeasureId) در
/// Configuration اعمال می‌شود.
/// </summary>
/// <remarks>
/// چرا واحد (UnitOfMeasureId) بخشی از کلید این قیمت‌گذاری است: قیمت هر
/// کارتن لزوماً ۲۴× قیمت هر عدد نیست (تخفیف عمده) — هر واحد باید قیمت
/// مستقل خودش را داشته باشد.
/// </remarks>
public class PriceListItem : TenantEntity
{
    public Guid PriceListId { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid UnitOfMeasureId { get; private set; }
    public Money Price { get; private set; } = default!;

    private PriceListItem() { }

    public static PriceListItem Create(Guid priceListId, Guid productId, Guid unitOfMeasureId, Money price)
    {
        return new PriceListItem
        {
            PriceListId = priceListId,
            ProductId = productId,
            UnitOfMeasureId = unitOfMeasureId,
            Price = price,
            CreatedAt = DateTime.UtcNow
        };
    }
}