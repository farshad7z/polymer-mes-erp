using Erp.Domain.Common;

namespace Erp.Domain.Entities.Core;

/// <summary>
/// نماینده‌ی یک شرکت مشترک در پلتفرم — ریشه‌ی کل جداسازی چندمستأجری پروژه.
/// طبق سند ۲ (بخش ۵). هر Entity دیگر در پروژه (به‌جز چند مورد سراسری مثل
/// UnitOfMeasure پایه یا خود Permission) نهایتاً از طریق TenantId به این
/// Entity ختم می‌شود.
/// </summary>
/// <remarks>
/// چرا AuditableEntity (نه TenantEntity): این Entity خودش ریشه‌ی سلسله‌مراتب
/// است؛ TenantId برای اشاره به خودش معنا ندارد.
///
/// سناریوی مرتبط (سند ۲، بخش ۶، سناریو ۱ — ثبت‌نام شرکت جدید):
/// این Entity در یک تراکنش دیتابیسی، هم‌زمان با ساخت اولین User (نقش Admin)،
/// کپی نقش‌های پیش‌فرض، **و ساخت LicenseInstallation مربوطه (طبق سند ۱۴)**
/// ساخته می‌شود — تا هرگز یک شرکت «نیمه‌ساخته» (بدون کاربر مدیر یا بدون
/// شناسه‌ی نصب لایسنسی) باقی نماند.
/// </remarks>
public class Tenant : AuditableEntity
{
    /// <summary>نام نمایشی شرکت — روی فاکتورها، مکاتبات، پنل مدیریت.</summary>
    public string CompanyName { get; private set; } = default!;

    /// <summary>
    /// شناسه‌ی زیردامنه برای تشخیص خودکار شرکت از URL (مثل acme.erp.com).
    /// چرا لازم است: بدون این، هر کاربر باید دستی مشخص کند به کدام شرکت
    /// متعلق است، که هم دردسر UX دارد هم ریسک انتخاب اشتباه شرکت و نشت داده.
    /// یکتایی این فیلد در سطح کل پلتفرم (نه فقط یک Tenant) در EF Configuration
    /// اعمال می‌شود، چون این تنها فیلد سراسری‌Unique در این Entity است.
    /// </summary>
    public string Subdomain { get; private set; } = default!;

    /// <summary>ارز پیش‌فرض شرکت — استفاده هرجا ارز صریح در تراکنش مشخص نشده باشد.</summary>
    public string DefaultCurrencyCode { get; private set; } = default!;

    /// <summary>
    /// آیا این شرکت فعال است. غیرفعال‌سازی (نه حذف) — طبق اصل کلی پروژه که
    /// هیچ داده‌ای واقعاً از بین نمی‌رود، تا تاریخچه‌ی مالی/عملیاتی/لایسنسی حفظ شود.
    /// </summary>
    public bool IsActive { get; private set; }

    /// <summary>
    /// سطح اشتراک فعلی. طبق سند ۱۴ (بخش ۱): این یک Cache است، نه منبع حقیقت.
    /// تغییرش فقط از طریق ChangeSubscriptionPlan()، و آن متد فقط باید از
    /// داخل LicenseValidationService فراخوانی شود (نه هیچ Handler دیگری).
    /// </summary>
    public SubscriptionPlan SubscriptionPlan { get; private set; }

    /// <summary>
    /// سازنده‌ی خصوصی خالی — فقط برای EF Core لازم است تا رکورد را از دیتابیس
    /// بازسازی کند. چرا private: تا تضمین شود هیچ‌کس در کد بیزینسی نمی‌تواند
    /// بدون عبور از قوانین اعتبارسنجی Create، یک Tenant نامعتبر بسازد.
    /// </summary>
    private Tenant() { }

    /// <summary>
    /// تنها راه مجاز ساخت یک شرکت جدید (Factory Method).
    /// چرا Factory Method نه `new Tenant()` مستقیم: تضمین می‌کند این Entity
    /// هرگز در حالت نامعتبر (مثلاً بدون CompanyName یا با کد ارز اشتباه)
    /// ساخته نشود — طبق الگوی استاندارد Rich Domain Model کل پروژه (سند ۲، بخش ۲).
    /// </summary>
    /// <param name="companyName">نام شرکت؛ نباید خالی باشد.</param>
    /// <param name="subdomain">
    /// زیردامنه دلخواه؛ یکتایی سراسری آن باید در Handler سطح بالاتر
    /// (RegisterTenantHandler، سند ۲ بخش ۸ مرحله ۱۰) چک شود، نه اینجا —
    /// چون این چک نیاز به کوئری روی دیتابیس دارد که در Domain (بدون هیچ
    /// وابستگی خارجی، طبق سند ۱ بخش ۳) امکان‌پذیر نیست.
    /// </param>
    /// <param name="defaultCurrencyCode">کد ارز سه‌حرفی طبق ISO 4217.</param>
    /// <exception cref="ArgumentException">اگر هرکدام از ورودی‌ها نامعتبر باشند.</exception>
    public static Tenant Create(string companyName, string subdomain, string defaultCurrencyCode)
    {
        if (string.IsNullOrWhiteSpace(companyName))
            throw new ArgumentException("نام شرکت نمی‌تواند خالی باشد.", nameof(companyName));

        if (string.IsNullOrWhiteSpace(subdomain))
            throw new ArgumentException("زیردامنه نمی‌تواند خالی باشد.", nameof(subdomain));

        if (string.IsNullOrWhiteSpace(defaultCurrencyCode) || defaultCurrencyCode.Length != 3)
            throw new ArgumentException(
                "کد ارز باید مطابق استاندارد ISO 4217 و دقیقاً ۳ حرفی باشد.",
                nameof(defaultCurrencyCode));

        return new Tenant
        {
            CompanyName = companyName,
            // چرا lowercase: زیردامنه در URL همیشه lowercase تفسیر می‌شود؛
            // یکسان‌سازی همین‌جا از عدم‌تطابق بعدی هنگام جست‌وجو/مقایسه جلوگیری می‌کند
            Subdomain = subdomain.ToLowerInvariant(),
            DefaultCurrencyCode = defaultCurrencyCode.ToUpperInvariant(),
            IsActive = true,
            SubscriptionPlan = SubscriptionPlan.Free, // هر شرکت جدید تا اعمال اولین لایسنس، در پلن رایگان است
            CreatedAt = DateTime.UtcNow
        };
    }

    /// <summary>
    /// غیرفعال‌سازی شرکت (مثلاً عدم پرداخت اشتراک یا درخواست مشتری).
    /// چرا متد به‌جای Setter مستقیم روی IsActive: طبق اصل Rich Domain Model
    /// (سند ۱، بخش ۷)، این متد در آینده می‌تواند منطق اضافی داشته باشد —
    /// مثلاً صدور یک Domain Event (`TenantDeactivatedEvent`) که باعث Revoke
    /// خودکار تمام RefreshToken های کاربران این شرکت شود؛ اگر این یک Setter
    /// ساده بود، هیچ نقطه‌ی مرکزی برای قلاب‌کردن (Hook) چنین منطقی نبود.
    /// </summary>
    public void Deactivate()
    {
        if (!IsActive) return; // جلوگیری از عملیات تکراری بی‌فایده (Idempotency ساده در سطح Domain)

        IsActive = false;
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// تغییر سطح اشتراک شرکت.
    /// </summary>
    /// <remarks>
    /// ⚠️ قانون فراخوانی حیاتی (طبق سند ۱۴، بخش ۱): این متد **فقط** باید از
    /// داخل LicenseValidationService فراخوانی شود — یعنی فقط بعد از اینکه
    /// یک LicenseGrant امضاشده و معتبر تایید شده است. هیچ Handler دیگری
    /// (مثلاً یک Endpoint اداری «تغییر دستی پلن») نباید مستقیم این متد را
    /// صدا بزند، چون این دقیقاً همان مسیر دور زدن سیستم لایسنس خواهد بود.
    ///
    /// چرا این محدودیت را کامپایلر enforce نمی‌کند (فقط یک قرارداد تیمی
    /// است): چون C# راهی برای «این متد فقط از کلاس X قابل فراخوانی است»
    /// ندارد مگر با InternalsVisibleTo محدودکننده که پیچیدگی غیرضروری اضافه
    /// می‌کند؛ به‌جایش این قانون در Code Review و در همین کامنت مستند می‌شود.
    /// </remarks>
    public void ChangeSubscriptionPlan(SubscriptionPlan newPlan)
    {
        if (SubscriptionPlan == newPlan) return; // Idempotency: تغییر به همان پلن فعلی، عملیات بی‌اثر است

        SubscriptionPlan = newPlan;
        UpdatedAt = DateTime.UtcNow;

        // TODO (توسعه آینده): اینجا دقیقاً همان‌جایی است که باید چک شود آیا
        // Tenant با تعداد کاربر/تجهیز فعلی‌اش، اصلاً می‌تواند به یک پلن
        // پایین‌تر تنزل کند (مثلاً اگر ۵۰ کاربر فعال دارد ولی پلن جدید فقط
        // ۱۰ کاربر مجاز می‌کند). فعلاً این چک پیاده نشده، ولی جای دقیقش همینجاست.
    }
}