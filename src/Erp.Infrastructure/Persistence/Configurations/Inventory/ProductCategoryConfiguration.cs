using Erp.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Erp.Infrastructure.Persistence.Configurations.Inventory;

public class ProductCategoryConfiguration : IEntityTypeConfiguration<ProductCategory>
{
    public void Configure(EntityTypeBuilder<ProductCategory> builder)
    {
        builder.ToTable("ProductCategories", schema: "inventory");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();

        // خود-ارجاعی (Self-Reference) را صریح تعریف نکرده بود — دلیل قبلی
        // («هر دو طرف هنوز کامل تعریف نشده») در مورد ProductCategory
        // صادق نبود، چون خودش هم فرزند هم والد است؛ نبود این FK یعنی
        // دیتابیس هیچ تضمینی نمی‌داد که ParentCategoryId به یک رکورد واقعی
        // اشاره می‌کند — دقیقاً نقض قانون طلایی FK سند ۱ (بخش ۴.۳).
        //
        // چرا Restrict (نه Cascade): طبق فلسفه‌ی کلی پروژه — حذف یک دسته
        // والد نباید به‌طور خودکار و زنجیره‌ای همه‌ی زیردسته‌هایش را هم پاک
        // کند؛ اگر Admin می‌خواهد یک دسته را حذف کند، باید ابتدا آگاهانه
        // تکلیف زیردسته‌هایش را مشخص کند (جابه‌جایی به دسته دیگر یا حذف دستی هرکدام).
        builder.HasOne<ProductCategory>()
            .WithMany()
            .HasForeignKey(x => x.ParentCategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        // چرا دو Index جدا (نه یک Index ساده روی TenantId+Name): طبق پیشنهاد
        // چون ParentCategoryId می‌تواند null باشد (دسته
        // ریشه)، و در PostgreSQL مقادیر NULL در Unique Index «متفاوت از هم»
        // در نظر گرفته می‌شوند (نه برابر)، یک Index ساده (TenantId,
        // ParentCategoryId, Name) هرگز تکراری‌بودن دو دسته‌ی ریشه هم‌نام را
        // تشخیص نمی‌داد. راه‌حل، دقیقاً همان الگوی Filtered Index که قبلاً
        // برای User.PersonnelCode (سند ۲) استفاده کردیم:

        // یکتایی نام در بین زیردسته‌های یک والد مشخص
        builder.HasIndex(x => new { x.TenantId, x.ParentCategoryId, x.Name })
            .IsUnique()
            .HasFilter("\"ParentCategoryId\" IS NOT NULL")
            .HasDatabaseName("UX_ProductCategories_TenantId_ParentCategoryId_Name");

        // یکتایی نام در بین دسته‌های ریشه (بدون والد)
        builder.HasIndex(x => new { x.TenantId, x.Name })
            .IsUnique()
            .HasFilter("\"ParentCategoryId\" IS NULL")
            .HasDatabaseName("UX_ProductCategories_TenantId_Name_RootOnly");
    }
}