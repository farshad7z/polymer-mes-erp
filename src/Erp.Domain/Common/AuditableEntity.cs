namespace Erp.Domain.Common;

/// <summary>
/// کلاس پایه برای تمام Entity هایی که نیاز به ردیابی «چه کسی، چه زمانی
/// ساخت/ویرایش/حذف کرد» دارند. طبق سند ۲ (بخش ۵) و سند ۱ (بخش ۱۰)، این
/// فیلدها روی هر Entity تکرار می‌شوند تا هر رکورد بدون نیاز به مراجعه به
/// جدول جداگانه‌ی AuditLog، حداقل اطلاعات پایه‌ی حسابرسی را همراه خودش
/// داشته باشد.
/// </summary>
/// <remarks>
/// سناریوی مرتبط (سند ۲، بخش ۶، سناریو‌های ۱ تا ۴): هر بار یک Entity ساخته،
/// ویرایش یا غیرفعال می‌شود، این فیلدها به‌صورت خودکار (توسط یک
/// SaveChangesInterceptor که در فاز ۱ ساخته می‌شود، نه دستی در هر Handler)
/// پر می‌شوند — تا فراموشی این کار در حتی یک Handler، یک نقطه‌کور در تاریخچه
/// ایجاد نکند.
///
/// چرا IsDeleted/DeletedAt/DeletedByUserId مستقیم اینجا (نه فقط روی Entity هایی
/// که واقعاً نیازش دارند): طبق تصمیم ساده‌سازی این پروژه، این فیلدها یک‌بار در
/// پایه تعریف می‌شوند و روی همه‌ی Entity ها یکسان در دسترس‌اند. نکته‌ی مهم برای
/// آینده: روی Entity های Immutable Ledger (مثل StockMovement، JournalEntry،
/// LicenseGrant، ProductionBatch) این فیلد هرگز نباید عملاً true شود — حتی
/// Soft Delete هم روی این‌ها ممنوع است؛ اصلاح فقط از طریق یک رکورد اصلاحی/Reversal
/// جدید انجام می‌شود (طبق قانون Immutable Ledger تکرارشده در اسناد ۳، ۴، ۱۲، ۱۴).
/// </remarks>
public abstract class AuditableEntity
{
    /// <summary>
    /// شناسه یکتای این رکورد. همیشه Guid.
    /// چرا Guid نه int (شمارنده صحیح): در سیستم چندمستأجری/توزیع‌شده، تولید
    /// شناسه بدون نیاز به هماهنگی و قفل (Lock) روی دیتابیس مرکزی ممکن می‌شود
    /// (طبق سند ۱، بخش ۹) — این برای Entity هایی مثل LicenseInstallation که
    /// شناسه‌شان باید کاملاً مستقل و غیرقابل‌حدس باشد، به‌خصوص حیاتی است.
    /// </summary>
    public Guid Id { get; protected set; } = Guid.NewGuid();

    /// <summary>
    /// تاریخ دقیق ساخت رکورد (UTC). توسط SaveChangesInterceptor سراسری
    /// خودکار پر می‌شود (سند ۲، بخش ۸، مرحله ۶) — هرگز دستی ست نشود، چون
    /// این‌جوری امکان دستکاری/فراموشی توسط توسعه‌دهنده از بین می‌رود.
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// کاربری که این رکورد را ساخته. Nullable چون بعضی عملیات سیستمی/Seed
    /// (مثلاً Seed اولیه‌ی Permission های پایه، یا ساخت خودکار LicenseGrant
    /// از طریق Background Job) بدون یک کاربر انسانی مشخص انجام می‌شوند.
    /// </summary>
    public Guid? CreatedByUserId { get; set; }

    /// <summary>تاریخ آخرین ویرایش. Nullable چون رکورد تازه‌ساخته‌شده هنوز ویرایش نشده.</summary>
    public DateTime? UpdatedAt { get; set; }

    /// <summary>کاربری که آخرین ویرایش را انجام داده.</summary>
    public Guid? UpdatedByUserId { get; set; }

    /// <summary>
    /// آیا این رکورد به‌صورت منطقی حذف شده است (Soft Delete).
    /// چرا هرگز Hard Delete نه: طبق اصل کلی تکرارشده در تمام اسناد پروژه
    /// (۱ تا ۱۴) — داده‌ای که در گزارش‌ها یا تراکنش‌های دیگر رفرنس شده،
    /// هرگز واقعاً حذف نمی‌شود تا آن گزارش‌ها/تراکنش‌ها نشکنند.
    /// </summary>
    public bool IsDeleted { get; set; }

    /// <summary>تاریخ حذف منطقی رکورد.</summary>
    public DateTime? DeletedAt { get; set; }

    /// <summary>کاربری که اقدام به حذف منطقی کرده — برای پاسخگویی در حسابرسی.</summary>
    public Guid? DeletedByUserId { get; set; }
}