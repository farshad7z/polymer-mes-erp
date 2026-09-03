using Erp.Domain.Common;
using System.Security.Cryptography;
using System.Text;

namespace Erp.Domain.Entities.Core;

/// <summary>
/// لنگر تشخیص دستکاری ساعت سیستم (Clock Tampering) — طبق سند ۱۴، بخش ۶.
/// </summary>
/// <remarks>
/// چرا این Entity لازم است (مشکل ریشه‌ای): در محیط کاملاً آفلاین (طبق الزام
/// صریح پروژه)، هیچ منبع «زمان مطلق و قابل‌اعتماد» بیرونی (نه NTP، نه پینگ
/// به سرور مرکزی) در دسترس نیست. اگر فقط به `DateTime.UtcNow` سیستم اعتماد
/// کنیم، کاربر می‌تواند ساعت را عقب بکشد تا لایسنس منقضی‌شده دوباره «معتبر»
/// به‌نظر برسد.
///
/// راه‌حل (Monotonic Ratchet): به‌جای اعتماد مطلق به ساعت، فقط «رفتن به عقب»
/// را تشخیص می‌دهیم — این Entity بالاترین زمانی که تا الان دیده را نگه
/// می‌دارد و هر تیک جدید باید بزرگ‌تر یا مساوی آن باشد.
///
/// چرا یک Hash Chain هم لازم است (لایه‌ی دوم دفاع): بدون آن، یک کاربر با
/// دسترسی مستقیم SQL (که در محیط On-Premise واقعی است) می‌تواند مستقیم
/// ستون LastObservedUtc را در دیتابیس UPDATE کند و همین بررسی را هم دور
/// بزند. با نگه‌داری یک Hash که به مقدار Hash قبلی وابسته است، هر دستکاری
/// مستقیم این رکورد (بدون عبور از متد Advance)، در تیک بعدی با یک Hash
/// نامنطبق کشف می‌شود.
///
/// صداقت فنی (طبق بحث این گفتگو): این روش «برگرداندن ساعت به عقب» را
/// تشخیص می‌دهد، ولی «جلو نگه‌داشتن مصنوعی ساعت» را نه — که مشکلی نیست چون
/// این کار فقط به ضرر خود مشتری است (لایسنسش زودتر از موعد واقعی منقضی می‌شود).
/// </remarks>
public class LicenseClockAnchor : AuditableEntity
{
    /// <summary>شرکتی که این لنگر ساعت به آن تعلق دارد — رابطه ۱-به-۱.</summary>
    public Guid TenantId { get; private set; }

    /// <summary>بالاترین زمانی (UTC) که سیستم تا الان دیده است.</summary>
    public DateTime LastObservedUtc { get; private set; }

    public int ObservedRollbackCount { get; private set; }

    /// <summary>
    /// SHA256(ChainHash قبلی + LastObservedUtc قبلی) — زنجیره‌ای که هر تغییر
    /// را به تاریخچه‌ی کامل قبل از خودش وابسته می‌کند.
    /// </summary>
    public string ChainHash { get; private set; } = default!;

    private LicenseClockAnchor() { }

    /// <summary>
    /// ساخت اولین لنگر ساعت برای یک Tenant تازه — با یک مقدار Seed ثابت
    /// ("GENESIS") به‌عنوان نقطه‌ی شروع زنجیره‌ی Hash.
    /// </summary>
    public static LicenseClockAnchor CreateInitial(Guid tenantId)
    {
        var now = DateTime.UtcNow;
        return new LicenseClockAnchor
        {
            TenantId = tenantId,
            LastObservedUtc = now,
            ChainHash = ComputeHash(seed: "GENESIS", timestamp: now),
            CreatedAt = now
        };
    }


    /// <summary>نتیجه‌ی بررسی یک تیک جدید ساعت.</summary>
    public enum ClockCheckResult
    {
        /// <summary>ساعت رو به جلو یا برابر بود؛ لنگر به‌روزرسانی شد.</summary>
        Advanced,

        /// <summary>
        /// ساعت سیستم پایین‌تر از لنگر بود — این می‌تواند به دلایل کاملاً عادی
        /// (Restore بک‌آپ، مشکل NTP، مهاجرت VM) رخ دهد و **هیچ اقدام تنبیهی
        /// (تنزل پلن، قفل) ندارد**. فقط برای اطلاع/حسابرسی ثبت می‌شود.
        /// </summary>
        ObservedButFrozen
    }

    /// <summary>
    /// این متد باید هر بار برنامه بالا می‌آید (و دوره‌ای، مثلاً هر چند ساعت
    /// یک‌بار، توسط یک Background Job) فراخوانی شود.
    /// </summary>
    /// <remarks>
    /// چرا این منطق داخل خود Entity است، نه در یک Handler/Service جداگانه:
    /// این یک قانون ذاتی و همیشگی مربوط به خود مفهوم «لنگر ساعت» است که فقط
    /// به وضعیت داخلی خودش (LastObservedUtc, ChainHash) وابسته است، نه به
    /// هیچ زیرساخت بیرونی (دیتابیس، شبکه) — دقیقاً همان اصل Rich Domain
    /// Model که در کل پروژه (مثلاً Tenant.ChangeSubscriptionPlan) رعایت شده.
    /// چرا این متد هرگز سیستم را «قفل» نمی‌کند، فقط لنگر را «یخ می‌زند»:
    /// طبق تصمیم این گفتگو (جایگزین ایده‌ی اولیه‌ی «تحمل ۷ روزه»)، به‌جای
    /// تعریف یک آستانه‌ی دلخواه که خودش قابل سوءاستفاده‌ی تکراری است، لنگر
    /// اصلاً هیچ‌وقت اجازه‌ی عقب‌رفتن پیدا نمی‌کند — ولی چون هیچ مجازاتی هم
    /// برای مشاهده‌ی یک ساعت عقب‌مانده وجود ندارد (فقط نادیده گرفته می‌شود)،
    /// خط تولید هرگز به‌خاطر یک رویداد کاملاً عادی (Restore بک‌آپ، باگ NTP)
    /// متوقف نمی‌شود. تمام چک‌های انقضای لایسنس باید از این لنگر بخوانند
    /// (نه از DateTime.UtcNow خام)، تا عقب‌کشیدن دستی ساعت هیچ فایده‌ای برای
    /// دور زدن انقضا نداشته باشد.
    /// </remarks>
    /// <param name="currentSystemTimeUtc">
    /// زمان فعلی سیستم (از فراخوان، معمولاً <c>DateTime.UtcNow</c>) — به‌عنوان
    /// پارامتر ورودی داده می‌شود (نه مستقیم داخل متد خوانده می‌شود) تا این
    /// متد در تست‌های Unit، بدون وابستگی به ساعت واقعی سیستم، قابل تست باشد.
    /// </param> 
    public ClockCheckResult Advance(DateTime currentSystemTimeUtc)
    {
        if (currentSystemTimeUtc < LastObservedUtc)
        {
            // عمداً هیچ فیلدی تغییر نمی‌کند — لنگر همان‌جا که بود می‌ماند.
            // این خودِ عدم‌تغییر است که هم امنیت (بی‌فایده‌بودن دستکاری) و هم
            // تداوم عملیاتی (عدم قفل) را هم‌زمان تضمین می‌کند.
            return ClockCheckResult.ObservedButFrozen;
        }

        ChainHash = ComputeHash(seed: ChainHash, timestamp: currentSystemTimeUtc);
        LastObservedUtc = currentSystemTimeUtc;
        UpdatedAt = DateTime.UtcNow;

        return ClockCheckResult.Advanced;
    }

    /// <summary>
    /// این مقدار (نه DateTime.UtcNow خام) باید برای تمام چک‌های انقضای لایسنس
    /// استفاده شود — طبق دلیل بالا.
    /// </summary>
    public DateTime EffectiveTimeForLicenseChecks => LastObservedUtc;

    /// <summary>
    /// محاسبه‌ی یک گام از زنجیره‌ی Hash.
    /// چرا فرمت ورودی Hash، رشته‌ی ساده "seed|timestamp" است (نه یک ساختار
    /// پیچیده‌تر): سادگی و قطعیت (Determinism) — این تابع باید همیشه، برای
    /// ورودی یکسان، خروجی یکسان بدهد تا بتوان در تیک بعدی صحت زنجیره را
    /// دوباره محاسبه و تایید کرد.
    /// </summary>
    private static string ComputeHash(string seed, DateTime timestamp)
    {
        var input = $"{seed}|{timestamp:O}"; // فرمت "O" (Round-trip) تضمین می‌کند تبدیل رفت‌وبرگشت DateTime بدون از‌دست‌دادن دقت باشد
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes);
    }
}