using Erp.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Erp.Infrastructure.Persistence.Configurations.Inventory;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products", schema: "inventory");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Sku).HasMaxLength(50).IsRequired();

        // چرا Unique روی (TenantId, Sku): طبق سند ۳ (بخش ۳) — دو کالای
        // متفاوت با یک کد، در گزارش‌ها و بارکد قابل تشخیص از هم نیستند.
        builder.HasIndex(x => new { x.TenantId, x.Sku })
            .IsUnique()
            .HasDatabaseName("UX_Products_TenantId_Sku");

        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000);
        builder.Property(x => x.Barcode).HasMaxLength(50);

        // چرا HasColumnType("jsonb") نه یک string ساده: طبق مزیت PostgreSQL که
        // در سند ۱ به‌عنوان دلیل انتخاب این دیتابیس ذکر شد — با JSONB، در آینده
        // می‌توان روی محتوای این فیلد Index از نوع GIN ساخت (برای Query سریع
        // روی ویژگی‌های خاص، مثلاً «همه کالاهایی که رنگشان قرمز است») بدون نیاز
        // به Migration ساختاری جدید؛ یک ستون text ساده این قابلیت را نداشت.
        builder.Property(x => x.CustomAttributesJson)
            .HasColumnType("jsonb")
            .HasColumnName("CustomAttributes");

        // چرا Money به‌صورت Owned Type نگاشت می‌شود (نه یک Entity جدا):
        // Money یک Value Object است، نه یک موجودیت مستقل با هویت خودش —
        // طبق الگوی استاندارد EF Core برای Value Object ها، OwnsOne باعث
        // می‌شود Amount/CurrencyCode به‌عنوان دو ستون ساده روی همان جدول
        // Products ذخیره شوند (نه یک جدول جدا و یک JOIN اضافه).
        builder.OwnsOne(x => x.CostPrice, money =>
        {
            money.Property(m => m.Amount)
                .HasColumnName("CostPriceAmount")
                .HasPrecision(18, 4); // طبق استاندارد دقت اعشاری سند ۲، بخش ۱

            money.Property(m => m.CurrencyCode)
                .HasColumnName("CostPriceCurrencyCode")
                .HasMaxLength(3);
        });

        builder.Property(x => x.MinimumStockLevel).HasPrecision(18, 4);

        builder.Property(x => x.IsActive).IsRequired();
    }
}