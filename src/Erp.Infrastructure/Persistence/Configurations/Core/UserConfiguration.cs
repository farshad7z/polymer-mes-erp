using Erp.Domain.Entities.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Erp.Infrastructure.Persistence.Configurations.Core;

/// <summary>
/// تنظیمات نگاشت Entity «User» — کاربران دارای دسترسی لاگین.
/// </summary>
/// <remarks>
/// چرا Username (نه Email) شناسه‌ی یکتای اصلی است: طبق تصمیم اصلاح‌شده‌ی
/// این پروژه (متناسب با واقعیت کف کارخانه)، بسیاری از اپراتورها ایمیل
/// ندارند؛ Username (معمولاً معادل شماره پرسنلی) شناسه‌ی همیشگی و قابل‌اتکای
/// ورود است، Email فقط یک کانال ارتباطی اختیاری باقی می‌ماند.
/// </remarks>
public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users", schema: "core");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Username)
            .HasMaxLength(100)
            .IsRequired();

        // چرا Unique روی (TenantId, Username): این جایگزین همان Unique قبلی
        // روی Email است — حالا Username شناسه‌ی اصلی ورود است، پس این فیلد
        // است که نباید در سطح یک شرکت تکراری باشد.
        builder.HasIndex(x => new { x.TenantId, x.Username })
            .IsUnique()
            .HasDatabaseName("UX_Users_TenantId_Username");

        // چرا Email دیگر Required نیست: طبق تصمیم بالا، اختیاری است.
        builder.Property(x => x.Email)
            .HasMaxLength(256)
            .IsRequired(false);

        // چرا اینجا Unique گذاشته نشده: چون Email می‌تواند null باشد و
        // چندین کاربر می‌توانند هم‌زمان Email=null داشته باشند — یک Unique
        // Index معمولی روی یک ستون Nullable در PostgreSQL، تمام مقادیر null
        // را «متفاوت از هم» در نظر می‌گیرد (نه یکسان)، پس تکنیکاً مشکلی
        // پیش نمی‌آمد؛ ولی چون Email دیگر شناسه اصلی نیست، اصلاً نیازی به
        // این محدودیت نداریم — فقط اگر بعداً بخواهیم «بازیابی رمز با ایمیل»
        // را پیاده کنیم، ممکن است بخواهیم این را اضافه کنیم.

        builder.Property(x => x.PersonnelCode)
            .HasMaxLength(30);

        // چرا این باید Unique (ولی فقط وقتی مقدار دارد) باشد: دو کارمند
        // رسمی نباید یک کد پرسنلی مشترک داشته باشند؛ از یک Filtered Unique
        // Index (فقط روی رکوردهایی که PersonnelCode خالی نیست) استفاده
        // می‌شود تا رکوردهایی با PersonnelCode=null (مثل پیمانکارها) این
        // محدودیت را نقض نکنند.
        builder.HasIndex(x => new { x.TenantId, x.PersonnelCode })
            .IsUnique()
            .HasFilter("\"PersonnelCode\" IS NOT NULL")
            .HasDatabaseName("UX_Users_TenantId_PersonnelCode");

        builder.Property(x => x.PasswordHash)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.LastName).HasMaxLength(100).IsRequired();

        builder.Property(x => x.IsActive).IsRequired();

        // ⚠️ چرا اینجا هیچ HasForeignKey برای EmployeeId نوشته نشده:
        // Entity «Employee» هنوز ساخته نشده (متعلق به سند ۶، ماژول HR، که
        // فازها بعدتر می‌آید). فعلاً EmployeeId فقط یک ستون Guid? ساده و
        // بدون قید FK واقعی است — یک «رفرنس نرم» (Soft Reference).
        //
        // TODO فاز HR (سند ۶): وقتی Entity Employee ساخته شد، این خط باید
        // اضافه شود تا طبق قانون طلایی FK سند ۱ (بخش ۴.۳)، این رابطه هم به
        // یک قید واقعی دیتابیس تبدیل شود:
        //
        //   builder.HasOne<Employee>()
        //       .WithOne()
        //       .HasForeignKey<User>(x => x.EmployeeId)
        //       .OnDelete(DeleteBehavior.SetNull);
        //
        // تا آن زمان، این ستون فقط یک عدد است بدون هیچ اعتبارسنجی دیتابیسی
        // که EmployeeId واقعاً به یک Employee موجود اشاره می‌کند یا نه —
        // این اعتبارسنجی باید موقتاً در سطح Handler (نه دیتابیس) انجام شود
        // اگر این فیلد قبل از فاز HR استفاده شود.
        builder.Property(x => x.EmployeeId);

        builder.Property(x => x.HasAccessToAllWarehouses).IsRequired().HasDefaultValue(false);
    }
}