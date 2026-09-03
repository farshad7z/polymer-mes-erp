using Erp.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Erp.Infrastructure.Persistence.Configurations.Inventory;

public class StorageLocationConfiguration : IEntityTypeConfiguration<StorageLocation>
{
    public void Configure(EntityTypeBuilder<StorageLocation> builder)
    {
        builder.ToTable("StorageLocations", schema: "inventory");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Code).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();

        builder.Property(x => x.LocationType)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        // چرا Unique روی (WarehouseId, Code) نه (TenantId, Code): طبق
        // طراحی Grok — کد مکان فقط باید در همان انبار یکتا باشد، نه در کل
        // شرکت؛ دو انبار مختلف می‌توانند هر دو یک مکان با کد «A-01» داشته
        // باشند (چون این کدها معمولاً مطابق نقشه‌ی فیزیکی هر انبار جداگانه چیده می‌شوند).
        builder.HasIndex(x => new { x.WarehouseId, x.Code })
            .IsUnique()
            .HasDatabaseName("UX_StorageLocations_WarehouseId_Code");

        // چرا Restrict: طبق فلسفه کلی پروژه — حذف یک انبار نباید خودکار و
        // بی‌سروصدا مکان‌های داخلش را هم پاک کند.
        builder.HasOne<Warehouse>()
            .WithMany()
            .HasForeignKey(x => x.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.IsActive).IsRequired();
    }
}