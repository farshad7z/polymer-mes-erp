using Erp.Domain.Entities.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Erp.Infrastructure.Persistence.Configurations.Core;

/// <summary>
/// تنظیمات نگاشت جدول واسط «UserRole» که رابطه‌ی چند-به-چند بین User و Role را مدیریت می‌کند.
/// طبق سند ۲ (بخش ۷)، یک کاربر می‌تواند چند نقش داشته باشد و یک نقش می‌تواند به چند کاربر تخصیص یابد.
/// </summary>
public class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> builder)
    {
        builder.ToTable("UserRoles", schema: "core");
        builder.HasKey(x => x.Id);

        // 🛡️ چرا Unique روی ترکیب (UserId, RoleId): 
        // یک کاربر نباید دو بار همان نقش را داشته باشد — این هم یک رکورد تکراری بی‌معناست 
        // و هم می‌تواند در گزارش «لیست نقش‌های کاربر» باعث نمایش تکراری و محاسبات اشتباه شود.
        builder.HasIndex(x => new { x.UserId, x.RoleId })
            .IsUnique()
            .HasDatabaseName("UX_UserRoles_UserId_RoleId");

        // این خط رو به Configure اضافه کن:

        // چرا از xmin استفاده می‌شود (نه یک ستون RowVersion دستی): PostgreSQL
        // به‌صورت بومی هر رکورد را با یک شماره تراکنش داخلی (xmin) نگه می‌دارد که
        // هر بار آن رکورد UPDATE شود، خودکار تغییر می‌کند — دقیقاً همان قابلیتی
        // که SQL Server با ستون rowversion به‌صورت دستی فراهم می‌کند، ولی اینجا
        // رایگان و بدون نیاز به یک ستون اضافه در دیتابیس در دسترس است.
        builder.Property<uint>("xmin")
            .HasColumnName("xmin")
            .IsRowVersion();

        // 🔗 ارتباط سمت User (یک UserRole متعلق به یک User است)
        // چرا Restrict: اگر کاربری حذف شد (حتی Soft Delete)، رکوردهای تاریخی نقش‌های او 
        // برای حسابرسی (AuditLog) باید حفظ شوند و حذف تصادفی User نباید UserRole ها را نابود کند.
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // 🔗 ارتباط سمت Role (یک UserRole به یک Role اشاره می‌کند)
        builder.HasOne<Role>()
            .WithMany()
            .HasForeignKey(x => x.RoleId)
            .OnDelete(DeleteBehavior.Restrict);

        // فیلتر سراسری Soft Delete (اگر در ErpDbContext ست نشده باشد)
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}