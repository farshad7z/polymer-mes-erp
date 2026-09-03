using Erp.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Erp.Infrastructure.Persistence.Configurations.Inventory;

public class UserWarehouseAccessConfiguration : IEntityTypeConfiguration<UserWarehouseAccess>
{
    public void Configure(EntityTypeBuilder<UserWarehouseAccess> builder)
    {
        builder.ToTable("UserWarehouseAccesses", schema: "inventory");
        builder.HasKey(x => x.Id);

        // چرا Unique روی (UserId, WarehouseId): طبق سند ۲، بخش ۷.۳ —
        // جلوگیری از رکورد تکراری بی‌معنا.
        builder.HasIndex(x => new { x.UserId, x.WarehouseId })
            .IsUnique()
            .HasDatabaseName("UX_UserWarehouseAccesses_UserId_WarehouseId");

        builder.Property(x => x.AccessLevel).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.HasOne<Erp.Domain.Entities.Core.User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Warehouse>()
            .WithMany()
            .HasForeignKey(x => x.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}