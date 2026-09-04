using Erp.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Erp.Infrastructure.Persistence.Configurations.Inventory;

public class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.ToTable("StockMovements", schema: "inventory");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.MovementType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.ReferenceType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Quantity).HasPrecision(18, 4);
        builder.Property(x => x.Note).HasMaxLength(500);

        builder.Property(x => x.SignedQuantity).HasPrecision(18, 4);

        builder.OwnsOne(x => x.UnitCost, money =>
        {
            money.Property(m => m.Amount).HasColumnName("UnitCostAmount").HasPrecision(18, 4);
            money.Property(m => m.CurrencyCode).HasColumnName("UnitCostCurrencyCode").HasMaxLength(3);
        });

        // چرا این دو Index (نه فقط یکی): پرتکرارترین Query های این جدول
        // دو نوعند — «موجودی فعلی یک کالا در یک انبار» (نیاز به فیلتر
        // ProductId+WarehouseId) و «تاریخچه کامل یک بازه زمانی» (نیاز به
        // TenantId+CreatedAt، طبق گزارش سند ۳ بخش ۶).
        builder.HasIndex(x => new { x.ProductId, x.WarehouseId })
            .HasDatabaseName("IX_StockMovements_ProductId_WarehouseId");

        builder.HasIndex(x => new { x.TenantId, x.CreatedAt })
            .HasDatabaseName("IX_StockMovements_TenantId_CreatedAt");

        // چرا همه FK ها Restrict هستند: طبق قانون Immutable Ledger —
        // هرگز نباید یک Product/Warehouse حذف شود در حالی که تاریخچه
        // StockMovement به آن وابسته است؛ این محدودیت دیتابیسی، آن
        // محافظت را در سطح داده هم تضمین می‌کند.
        builder.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StorageLocation>().WithMany().HasForeignKey(x => x.StorageLocationId).OnDelete(DeleteBehavior.Restrict);
    }
}