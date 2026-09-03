using Erp.Application.Common.Interfaces;

namespace Erp.Infrastructure.Services;

/// <summary>
/// پیاده‌سازی IPasswordHasher با الگوریتم BCrypt.
/// </summary>
/// <remarks>
/// چرا BCrypt (نه SHA256/MD5 ساده): طبق سند ۷ (بخش ۲)، الگوریتم هش رمز
/// عبور باید «کند-عمدی» (Deliberately Slow) باشد — BCrypt عمداً کند طراحی
/// شده تا حمله‌ی Brute-force (امتحان میلیون‌ها رمز در ثانیه) را از نظر
/// زمانی غیرعملی کند؛ الگوریتم‌های هش سریع (مثل SHA256 خام) که برای
/// یکپارچگی داده طراحی شده‌اند، دقیقاً به همین دلیل برای رمز عبور مناسب
/// نیستند (سریع بودنشان، حمله را هم سریع می‌کند).
///
/// چرا WorkFactor=12 (نه پیش‌فرض یا عددی دیگر): این عدد تعادل بین امنیت
/// (کندتر=امن‌تر در برابر Brute-force) و تجربه کاربری (کندتر=صبر بیشتر
/// موقع لاگین) است؛ ۱۲ مقدار توصیه‌شده‌ی رایج برای سال‌های اخیر است — اگر
/// در آینده سخت‌افزار سریع‌تر شد، این عدد باید افزایش یابد (بدون نیاز به
/// تغییر رمزهای قبلاً هش‌شده، چون WorkFactor داخل خود رشته‌ی هش ذخیره می‌شود).
/// </remarks>
public class BCryptPasswordHasher : IPasswordHasher
{
    private const int WorkFactor = 12;

    public string Hash(string plainPassword)
    {
        return BCrypt.Net.BCrypt.HashPassword(plainPassword, workFactor: WorkFactor);
    }

    public bool Verify(string plainPassword, string passwordHash)
    {
        return BCrypt.Net.BCrypt.Verify(plainPassword, passwordHash);
    }
}