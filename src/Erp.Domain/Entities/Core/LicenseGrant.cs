using Erp.Domain.Common;

namespace Erp.Domain.Entities.Core;

/// <summary>
/// یک تلاش برای اعمال لایسنس (موفق یا ناموفق) — Immutable Ledger، دقیقاً با
/// همان فلسفه‌ی StockMovement (سند ۳) و JournalEntry (سند ۴) در بقیه‌ی این
/// پروژه: هر رویداد یک رکورد جدید است، هیچ رکوردی هرگز ویرایش نمی‌شود.
/// </summary>
/// <remarks>
/// چرا این باید Immutable Ledger باشد (طبق سند ۱۴، بخش ۴): تاریخچه‌ی کامل
/// «چه پلنی، در چه زمانی، بر اساس چه توکنی، توسط چه کسی اعمال شد» باید
/// همیشه برای حسابرسی در دسترس بماند — دقیقاً همان دلیلی که StockMovement
/// هم هرگز Update/Delete نمی‌شود، بلکه با Reversal اصلاح می‌شود.
///
/// سناریوی مرتبط (سند ۱۴، بخش ۱۰.۲ و ۱۰.۳): این Entity هم مسیر موفق (Applied)
/// و هم مسیر ناموفق (Rejected) را با دو Factory Method جدا پوشش می‌دهد —
/// تا فراخوان (LicenseValidationService) هرگز نتواند یک لایسنس معتبر را با
/// فیلدهای نامعتبر بسازد یا برعکس.
/// </remarks>
public class LicenseGrant : AuditableEntity
{
    /// <summary>نصبی که این تلاش لایسنس روی آن انجام شده.</summary>
    public Guid LicenseInstallationId { get; private set; }

    /// <summary>
    /// متن کامل و خام JWT دریافتی از مشتری.
    /// چرا این متن کامل ذخیره می‌شود (نه فقط نتیجه‌ی تفسیرشده): اگر بعداً
    /// کشف شد یک لایسنس مشکوک/جعلی بوده، این متن خام برای بررسی دقیق‌تر
    /// (مثلاً decode دستی و مقایسه Payload) در دسترس می‌ماند.
    /// </summary>
    public string RawTokenText { get; private set; } = default!;

    /// <summary>پلنی که این لایسنس (در صورت موفقیت) اعطا می‌کند.</summary>
    public SubscriptionPlan ValidatedPlan { get; private set; }

    /// <summary>سقف تعداد ماشین‌آلات مجاز طبق این لایسنس — پایه‌ی توسعه‌ی آینده.</summary>
    public int? ValidatedMaxMachines { get; private set; }

    /// <summary>سقف تعداد کاربران مجاز طبق این لایسنس — پایه‌ی توسعه‌ی آینده.</summary>
    public int? ValidatedMaxUsers { get; private set; }

    /// <summary>
    /// Snapshot از claim های iat/exp خود توکن — چرا Snapshot و نه رفرنس زنده
    /// به محتوای توکن: چون خود RawTokenText یک متن خام است، این دو فیلد
    /// امکان Query سریع (مثلاً «همه لایسنس‌هایی که تا فلان تاریخ منقضی
    /// می‌شوند») را بدون نیاز به Parse مجدد JWT در هر بار خواندن می‌دهند.
    /// </summary>
    public DateTime IssuedAtUtc { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }

    /// <summary>چه زمانی این تلاش (موفق یا ناموفق) واقعاً رخ داده — ممکن است با IssuedAtUtc فرق کند.</summary>
    public DateTime AppliedAt { get; private set; }

    public LicenseGrantStatus Status { get; private set; }

    /// <summary>در صورت Rejected، دلیل دقیق رد شدن — برای نمایش به Admin و حسابرسی امنیتی.</summary>
    public string? RejectionReason { get; private set; }

    private LicenseGrant() { }

    /// <summary>
    /// ثبت یک لایسنس موفق. تنها راه ساخت یک LicenseGrant با Status=Applied.
    /// </summary>
    /// <remarks>
    /// چرا این متد پارامترهای از‌قبل‌اعتبارسنجی‌شده می‌گیرد (نه خود توکن خام):
    /// طبق اصل تفکیک مسئولیت پروژه (سند ۱، بخش ۳)، اعتبارسنجی امضا/ساختار
    /// JWT کار LicenseTokenValidator (لایه Infrastructure) است، نه این Entity
    /// در لایه Domain (که طبق قانون کلی معماری، هیچ وابستگی خارجی از جمله
    /// کتابخانه JWT نباید داشته باشد). این متد فقط "نتیجه‌ی از‌قبل‌تایید‌شده"
    /// را ثبت می‌کند.
    /// </remarks>
    public static LicenseGrant CreateApplied(
        Guid licenseInstallationId,
        string rawTokenText,
        SubscriptionPlan plan,
        int? maxMachines,
        int? maxUsers,
        DateTime issuedAtUtc,
        DateTime expiresAtUtc)
    {
        return new LicenseGrant
        {
            LicenseInstallationId = licenseInstallationId,
            RawTokenText = rawTokenText,
            ValidatedPlan = plan,
            ValidatedMaxMachines = maxMachines,
            ValidatedMaxUsers = maxUsers,
            IssuedAtUtc = issuedAtUtc,
            ExpiresAtUtc = expiresAtUtc,
            AppliedAt = DateTime.UtcNow,
            Status = LicenseGrantStatus.Applied,
            CreatedAt = DateTime.UtcNow
        };
    }

    /// <summary>
    /// ثبت یک تلاش ناموفق — طبق سند ۱۴ (بخش ۴)، این هم باید ثبت شود، نه
    /// فقط یک پیام خطای زودگذر به کاربر نمایش داده و فراموش شود.
    /// </summary>
    /// <param name="reason">
    /// دلیل دقیق رد شدن (مثلاً «امضای دیجیتال نامعتبر است» یا «این لایسنس
    /// برای نصب دیگری صادر شده است») — برای نمایش شفاف به Admin مشتری و
    /// همچنین حسابرسی امنیتی داخلی.
    /// </param>
    public static LicenseGrant CreateRejected(Guid licenseInstallationId, string rawTokenText, string reason)
    {
        return new LicenseGrant
        {
            LicenseInstallationId = licenseInstallationId,
            RawTokenText = rawTokenText,
            // چرا ValidatedPlan=Free اینجا: این فیلد در حالت Rejected از نظر
            // بیزینسی بی‌معناست (هیچ پلنی اعطا نشده)، ولی چون Non-nullable
            // تعریف شده (برای سادگی Query در حالت موفق)، یک مقدار خنثی نیاز دارد
            ValidatedPlan = SubscriptionPlan.Free,
            AppliedAt = DateTime.UtcNow,
            Status = LicenseGrantStatus.Rejected,
            RejectionReason = reason,
            CreatedAt = DateTime.UtcNow
        };
    }
}