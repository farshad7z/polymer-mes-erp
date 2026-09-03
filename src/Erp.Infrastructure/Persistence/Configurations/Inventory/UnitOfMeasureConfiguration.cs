using Erp.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Erp.Infrastructure.Persistence.Configurations.Inventory;

public class UnitOfMeasureConfiguration : IEntityTypeConfiguration<UnitOfMeasure>
{
    public void Configure(EntityTypeBuilder<UnitOfMeasure> builder)
    {
        builder.ToTable("UnitsOfMeasure", schema: "inventory");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Symbol).HasMaxLength(10).IsRequired();
        builder.Property(x => x.UnitType).HasConversion<string>().HasMaxLength(20).IsRequired();

        // چرا اینجا هیچ Unique Index روی (TenantId, Name) گذاشته نشده
        // (برخلاف اکثر Entity های دیگر): چون TenantId می‌تواند null باشد
        // (واحدهای سراسری) و منطق یکتایی این مورد خاص («آیا این نام واحد
        // در بین واحدهای سراسری + واحدهای این Tenant تکراری است؟») پیچیده‌تر
        // از یک Index ساده دیتابیسی است — این چک در سطح Handler انجام می‌شود.

        // چرا این Entity هرگز نباید فیلتر خودکار TenantId بگیرد (یادآوری
        // فنی مهم): طبق طراحی ErpDbContext.ApplyGlobalQueryFilters، فقط
        // Entity هایی که از TenantEntity ارث‌بری می‌کنند فیلتر TenantId
        // می‌گیرند؛ UnitOfMeasure از AuditableEntity ارث‌بری می‌کند، پس این
        // فیلتر رویش اعمال نمی‌شود — فقط فیلتر IsDeleted دارد. این دقیقاً
        // همان رفتاری است که برای نمایش واحدهای سراسری به همه‌ی Tenant ها لازم است.
    }
}