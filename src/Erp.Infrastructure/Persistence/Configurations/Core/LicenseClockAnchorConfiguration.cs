using Erp.Domain.Entities.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Erp.Infrastructure.Persistence.Configurations.Core;

/// <summary>
/// تنظیمات نگاشت Entity «LicenseClockAnchor» — طبق سند ۱۴ (بخش ۶).
/// </summary>
public class LicenseClockAnchorConfiguration : IEntityTypeConfiguration<LicenseClockAnchor>
{
    public void Configure(EntityTypeBuilder<LicenseClockAnchor> builder)
    {
        builder.ToTable("LicenseClockAnchors", schema: "core");
        builder.HasKey(x => x.Id);

        // چرا دقیقاً ۶۴ کاراکتر: خروجی SHA256 به‌صورت Hex String همیشه دقیقاً
        // ۶۴ کاراکتر است (۳۲ بایت × ۲ کاراکتر Hex به‌ازای هر بایت) — این
        // محدودیت دقیق، هم فضای دیتابیس را بهینه نگه می‌دارد هم یک لایه‌ی
        // اعتبارسنجی ساده (اگر مقداری با طول متفاوت وارد شود، خطا می‌دهد).
        builder.Property(x => x.ChainHash)
            .HasMaxLength(64)
            .IsRequired();

        // چرا Unique روی TenantId: رابطه ۱-به-۱ — هر شرکت دقیقاً یک لنگر
        // ساعت دارد که در طول عمر نصب، پیوسته جلو کشیده می‌شود (نه رکورد
        // جدید برای هر تیک، طبق تصمیم سادگی سند ۱۴).
        builder.HasIndex(x => x.TenantId)
            .IsUnique()
            .HasDatabaseName("UX_LicenseClockAnchors_TenantId");

        // ⬇️ این خط جدیدیه که باید اضافه بشه (همین‌جا، هرجای داخل Configure)
        builder.Property(x => x.ObservedRollbackCount)
            .IsRequired()
            .HasDefaultValue(0);

    }
}