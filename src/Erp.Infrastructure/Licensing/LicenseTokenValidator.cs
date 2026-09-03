using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;

namespace Erp.Infrastructure.Licensing;

/// <summary>
/// خروجی معتبر یک توکن لایسنس، بعد از عبور موفق از تمام چک‌های رمزنگاری.
/// </summary>
/// <remarks>
/// چرا این یک record جداست (نه استفاده مستقیم از JwtSecurityToken): این
/// نوع، فقط دقیقاً فیلدهایی که ماژول لایسنسینگ پروژه به آن‌ها نیاز دارد را
/// نشان می‌دهد — جدا از جزئیات پیاده‌سازی JWT (که کتابخانه‌محور و می‌تواند
/// در آینده عوض شود)، طبق اصل تفکیک لایه‌ها در کل پروژه.
/// </remarks>
public sealed record LicensePayload(
    string CompanyCode,
    string InstallationId,
    string LicenseType,
    int MaxMachines,
    int MaxUsers,
    DateTime ExpiresAtUtc
);

/// <summary>
/// مسئول تایید رمزنگاری‌شده‌ی یک توکن لایسنس (JWT امضاشده با RS512).
/// </summary>
/// <remarks>
/// چرا این کلاس جدا از LicenseValidationService (که چک‌های بیزینسی مثل
/// تطابق InstallationId و Monotonic Clock را انجام می‌دهد) است: این کلاس
/// فقط یک مسئولیت خالص و متمرکز دارد — «آیا امضای این رشته معتبر است و
/// ساختارش درست است» — بدون هیچ نیاز به خواندن دیتابیس. این تفکیک دقیقاً
/// همان اصل تفکیک Infrastructure/Application است که در کل پروژه (سند ۱،
/// بخش ۳) رعایت شده: این کلاس در Infrastructure است چون از یک کتابخانه‌ی
/// خارجی (System.IdentityModel.Tokens.Jwt) استفاده می‌کند؛ منطق بیزینسی
/// بالادستی (LicenseValidationService) در Application قرار می‌گیرد و فقط
/// به نتیجه‌ی این کلاس (LicensePayload یا خطا) وابسته است.
/// </remarks>
public class LicenseTokenValidator
{
    /// <summary>
    /// تلاش برای اعتبارسنجی یک توکن لایسنس.
    /// </summary>
    /// <param name="licenseToken">رشته‌ی خام JWT که کاربر Admin از فایل/Paste دریافت کرده.</param>
    /// <param name="errorMessage">در صورت شکست، توضیح دقیق و قابل‌نمایش به کاربر.</param>
    /// <returns>
    /// اگر معتبر بود، یک LicensePayload کامل؛ در غیر این‌صورت null (و
    /// errorMessage پر می‌شود).
    /// </returns>
    /// <remarks>
    /// سناریوی مرتبط (سند ۱۴، بخش ۱۰.۳ — تلاش با لایسنس دستکاری‌شده): اگر
    /// حتی یک بایت از Payload توکن (مثلاً مقدار license_type از BASIC به
    /// PRO) بعد از امضا دستکاری شده باشد، امضای RS512 دیگر با محتوا تطابق
    /// نخواهد داشت و ValidateToken یک Exception می‌اندازد که در بلوک catch
    /// زیر به یک پیام Business قابل‌فهم تبدیل می‌شود.
    /// </remarks>
    public LicensePayload? TryValidate(string licenseToken, out string? errorMessage)
    {
        errorMessage = null;
        var handler = new JwtSecurityTokenHandler();

        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            // چرا این رشته باید دقیقاً با claim "iss" ابزار Python یکی باشد:
            // این یک لایه‌ی دفاعی اضافه است — حتی اگر (به‌صورت فرضی) یک
            // کلید خصوصی دیگری هم به‌دست کسی برسد ولی iss متفاوتی امضا کند،
            // این چک هم باید رد شود.
            ValidIssuer = "PolymerMES_Authority",

            // چرا Audience چک نمی‌شود: در این فاز فقط یک محصول (این پروژه)
            // وجود دارد؛ اگر در آینده چند محصول مختلف از همین زیرساخت
            // لایسنس‌دهی استفاده کردند، این باید true شود و یک Audience
            // مشخص برای هر محصول تعریف شود.
            ValidateAudience = false,

            // چرا اینجا false: طبق طراحی سند ۱۴ (بخش ۶)، بررسی انقضا نباید
            // صرفاً به ساعت خام سیستم اعتماد کند (چالش Clock Tampering) — این
            // چک به‌صورت دستی، بعد از عبور موفق از Monotonic Clock Anchor،
            // در LicenseValidationService (نه اینجا) انجام می‌شود.
            ValidateLifetime = false,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new RsaSecurityKey(LicensePublicKeyProvider.GetRsaPublicKey()),

            // ⚠️ حیاتی‌ترین خط این کلاس — دفاع در برابر Algorithm Confusion
            // Attack: بدون این خط صریح، یک توکن جعلی با الگوریتم دستکاری‌شده
            // در Header (مثلاً تغییر از RS512 به HS256، و استفاده از خود
            // کلید عمومی RSA به‌عنوان یک رمز مشترک HMAC) می‌تواند به اشتباه
            // معتبر تشخیص داده شود. با پین‌کردن صریح این لیست، حتی اگر مهاجم
            // Header توکن را دستکاری کند، ValidateToken فقط RS512 را می‌پذیرد.
            ValidAlgorithms = [SecurityAlgorithms.RsaSha512]
        };

        try
        {
            var principal = handler.ValidateToken(licenseToken, validationParameters, out var validatedToken);
            var jwtToken = (JwtSecurityToken)validatedToken;

            return new LicensePayload(
                CompanyCode: principal.FindFirst("company_code")?.Value ?? "",
                InstallationId: principal.FindFirst("installation_id")?.Value ?? "",
                LicenseType: principal.FindFirst("license_type")?.Value ?? "",
                MaxMachines: int.Parse(principal.FindFirst("max_machines")?.Value ?? "0"),
                MaxUsers: int.Parse(principal.FindFirst("max_users")?.Value ?? "0"),
                ExpiresAtUtc: jwtToken.ValidTo
            );
        }
        catch (Exception ex)
        {
            // چرا Exception گرفته و به یک پیام ساده تبدیل می‌شود، نه اجازه
            // پرتاب مستقیم به بالا: طبق Result Pattern کل پروژه (سند ۲،
            // بخش ۳)، خطای «لایسنس نامعتبر» یک خطای Business قابل‌پیش‌بینی
            // است (کاربر ممکن است فایل اشتباه یا قدیمی آپلود کند)، نه یک
            // استثنای سیستمی که باید کل درخواست را با یک صفحه خطای عمومی
            // متوقف کند.
            errorMessage = $"فایل لایسنس نامعتبر یا دستکاری‌شده است: {ex.Message}";
            return null;
        }
    }
}