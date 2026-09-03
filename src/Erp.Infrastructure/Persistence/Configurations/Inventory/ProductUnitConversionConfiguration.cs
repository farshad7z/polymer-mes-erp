using Erp.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Erp.Infrastructure.Persistence.Configurations.Inventory;

public class ProductUnitConversionConfiguration : IEntityTypeConfiguration<ProductUnitConversion>
{
    public void Configure(EntityTypeBuilder<ProductUnitConversion> builder)
    {
        builder.ToTable("ProductUnitConversions", schema: "inventory");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ConversionFactor).HasPrecision(18, 6); // طبق سند ۲، بخش ۱ — دقت بالاتر برای ضرایب تبدیل

        // چرا Unique روی (ProductId, UnitOfMeasureId): یک کالا نباید دو بار
        // برای یک واحد فرعی، دو تا ضریب تبدیل متفاوت داشته باشد — این ابهام است.
        builder.HasIndex(x => new { x.ProductId, x.UnitOfMeasureId })
            .IsUnique()
            .HasDatabaseName("UX_ProductUnitConversions_ProductId_UnitOfMeasureId");

        // چرا FK به Product (Restrict، نه Cascade): طبق فلسفه‌ی کلی پروژه
        // — هیچ‌چیز نباید ناگهانی و زنجیره‌ای حذف شود؛ اگر یک Product قرار
        // است حذف شود، ابتدا باید تبدیل‌های واحدش آگاهانه مدیریت شوند.
        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}