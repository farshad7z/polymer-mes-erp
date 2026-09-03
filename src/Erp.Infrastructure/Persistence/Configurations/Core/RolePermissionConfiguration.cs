using Erp.Domain.Entities.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Erp.Infrastructure.Persistence.Configurations.Core;

/// <summary>
/// تنظیمات نگاشت جدول واسط Many-to-Many بین Role و Permission.
/// </summary>
public class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("RolePermissions", schema: "core");
        builder.HasKey(x => x.Id);

        // چرا Unique روی ترکیب (RoleId, PermissionId): جلوگیری از رکورد
        // تکراری بی‌معنا — یک Permission نباید دو بار به یک Role اضافه شود.
        builder.HasIndex(x => new { x.RoleId, x.PermissionId })
            .IsUnique()
            .HasDatabaseName("UX_RolePermissions_RoleId_PermissionId");

        // چرا Restrict (نه Cascade) روی حذف Role/Permission: طبق فلسفه‌ی
        // کلی پروژه که هیچ‌چیزی «ناگهانی و زنجیره‌ای» حذف نمی‌شود؛ اگر یک
        // Role یا Permission قرار است از رده خارج شود، باید ابتدا آگاهانه
        // این رابطه‌ها مدیریت شوند، نه اینکه EF Core خودکار و بی‌سروصدا
        // آن‌ها را پاک کند.
        builder.HasOne<Role>()
            .WithMany()
            .HasForeignKey(x => x.RoleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Permission>()
            .WithMany()
            .HasForeignKey(x => x.PermissionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}