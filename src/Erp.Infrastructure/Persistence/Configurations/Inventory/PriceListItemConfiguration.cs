using Erp.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Erp.Infrastructure.Persistence.Configurations.Inventory;

public class PriceListItemConfiguration : IEntityTypeConfiguration<PriceListItem>
{
    public void Configure(EntityTypeBuilder<PriceListItem> builder)
    {
        builder.ToTable("PriceListItems", schema: "inventory");
        builder.HasKey(x => x.Id);

        // چرا Unique روی سه‌تایی (PriceListId, ProductId, UnitOfMeasureId):
        // طبق سند ۳ (بخش ۳) — برای یک ترکیب مشخص، فقط یک قیمت معتبر می‌تواند
        // وجود داشته باشد، وگرنه سیستم نمی‌داند کدام را استفاده کند.
        builder.HasIndex(x => new { x.PriceListId, x.ProductId, x.UnitOfMeasureId })
            .IsUnique()
            .HasDatabaseName("UX_PriceListItems_PriceListId_ProductId_UnitOfMeasureId");

        builder.OwnsOne(x => x.Price, money =>
        {
            money.Property(m => m.Amount).HasColumnName("PriceAmount").HasPrecision(18, 4);
            money.Property(m => m.CurrencyCode).HasColumnName("PriceCurrencyCode").HasMaxLength(3);
        });

        builder.HasOne<PriceList>()
            .WithMany()
            .HasForeignKey(x => x.PriceListId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}