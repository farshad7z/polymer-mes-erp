using Erp.Domain.Entities.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Erp.Infrastructure.Persistence.Configurations.Core;

/// <summary>
/// تنظیمات نگاشت (Mapping) Entity «Tenant» به جدول واقعی دیتابیس.
/// </summary>
/// <remarks>
/// طبق سند ۱ (بخش ۴.۲)، این جدول در Schema «core» قرار می‌گیرد — نه Schema
/// پیش‌فرض «public» — تا در ابزار مدیریتی (pgAdmin/DBeaver) بلافاصله معلوم
/// باشد این جدول به کدام ماژول تعلق دارد.
///
/// ⚠️ نکته حیاتی که در این فایل عمداً غایب است: هیچ `builder.HasQueryFilter(...)`
/// اینجا نوشته نمی‌شود. چرا: فیلتر Soft Delete (و برای Entity های TenantEntity،
/// فیلتر TenantId هم) به‌صورت مرکزی و خودکار در ErpDbContext.ApplyGlobalQueryFilters
/// اعمال می‌شود (طبق سند ۲، بخش ۸). اگر اینجا هم یک HasQueryFilter جداگانه
/// نوشته شود، آن فیلتر مرکزی را کاملاً Override می‌کند — این دقیقاً همان
/// باگی بود که در بررسی کد اولیه این پروژه پیدا و اصلاح شد.
/// </remarks>
public class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        // نام جدول جمع (Tenants) طبق قرارداد نام‌گذاری سند ۱، بخش ۱۰
        builder.ToTable("Tenants", schema: "core");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.CompanyName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(t => t.Subdomain)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(t => t.DefaultCurrencyCode)
            .HasMaxLength(3)
            .IsRequired();

        // چرا Unique روی Subdomain و در سطح سراسری (نه فقط Tenant، چون Tenant
        // خودش این Entity است): این تنها راه سیستم برای تشخیص خودکار «کدام
        // شرکت» از روی URL است (سند ۲، بخش ۵)؛ تکراری بودن یعنی ابهام مستقیم
        // در تشخیص هویت شرکت و ریسک نشت داده بین دو شرکت که به‌اشتباه یک
        // Subdomain مشترک دارند.
        builder.HasIndex(t => t.Subdomain)
            .IsUnique()
            .HasDatabaseName("UX_Tenants_Subdomain");

        // چرا Enum به‌صورت string ذخیره می‌شود، نه عدد خام: خوانایی مستقیم
        // در دیتابیس هنگام بررسی دستی (یک SELECT ساده نشان می‌دهد "Free"،
        // نه یک عدد 1 که باید حفظ باشی یعنی چه) — هزینه‌ی این خوانایی، چند
        // بایت فضای بیشتر است که برای این جدول کوچک (تعداد کل شرکت‌ها،
        // نه تراکنش‌های پرحجم) کاملاً ناچیز است.
        builder.Property(t => t.SubscriptionPlan)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(t => t.IsActive)
            .IsRequired();
    }
}