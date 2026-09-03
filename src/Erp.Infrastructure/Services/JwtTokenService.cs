using Erp.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Erp.Infrastructure.Services;

/// <summary>
/// پیاده‌سازی ITokenService با استاندارد JWT، امضاشده با کلید متقارن HMAC (HS256).
/// </summary>
/// <remarks>
/// چرا HS256 اینجا کافی است (برخلاف RS512 اجباری در LicenseTokenValidator
/// سند ۱۴): امضای RSA نامتقارن وقتی لازم است که «صادرکننده» و «تاییدکننده»
/// دو سیستم کاملاً جدا باشند (مثل ابزار Python صدور لایسنس در برابر سرور
/// C# مشتری). اینجا، همان سرور Erp.Api که توکن را صادر می‌کند، خودش هم
/// آن را (در درخواست بعدی همان کاربر) تایید می‌کند — پس یک کلید مشترک و
/// متقارن، بدون نیاز به پیچیدگی کلید عمومی/خصوصی، کاملاً کافی و امن است.
/// </remarks>
public class JwtTokenService : ITokenService
{
    private readonly string _signingKey;
    private readonly TimeSpan _accessTokenLifetime;

    public JwtTokenService(IConfiguration configuration)
    {
        // چرا از appsettings خوانده می‌شود (نه Hardcode مثل چیزی که در ابزار
        // Python دیدیم و مشکل امنیتی داشت): این مقدار در appsettings.Development.json
        // (که در .gitignore است) یا در Production از طریق Environment Variable/Key
        // Vault خوانده می‌شود — طبق قانون Secrets Management سند ۷، بخش ۳.
        _signingKey = configuration["Jwt:SigningKey"]
            ?? throw new InvalidOperationException("Jwt:SigningKey در پیکربندی یافت نشد.");

        // چرا ۳۰ دقیقه (طبق سند ۷، بخش ۲): طول عمر کوتاه Access Token یعنی
        // اگر توکن دزدیده شود، پنجره‌ی سوءاستفاده محدود می‌ماند.
        _accessTokenLifetime = TimeSpan.FromMinutes(30);
    }

    public string GenerateAccessToken(Guid userId, Guid tenantId, IReadOnlyList<string> permissionCodes)
    {
        var claims = new List<Claim>
        {
            // چرا "sub" (Subject) برای UserId: استاندارد JWT برای شناسه اصلی صاحب توکن
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            // چرا یک Claim سفارشی برای TenantId (نه استاندارد JWT): چون
            // چندمستأجری یک مفهوم اختصاصی این پروژه است، نه بخشی از
            // استاندارد JWT؛ این دقیقاً همان Claim ای است که ITenantProvider
            // واقعی (جایگزین TemporaryTenantProvider) از آن TenantId را می‌خواند
            new Claim("tenant_id", tenantId.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()) // شناسه یکتای خود توکن، برای جلوگیری از تکرار احتمالی
        };

        // چرا هر Permission یک Claim جداست (نه یک رشته‌ی واحد جدا‌شده با
        // کاما): چون context.User.Claims در PermissionAuthorizationHandler
        // یک لیست از Claim های مستقل با نوع "permission" را چک می‌کند —
        // این استاندارد رایج JWT برای نمایش «مجموعه‌ای از مقادیر» است (دقیقاً
        // مثل نحوه‌ی نمایش چند Role در بسیاری از سیستم‌های JWT دیگر).
        claims.AddRange(permissionCodes.Select(code => new Claim("permission", code)));

        // چرا هر Permission یک Claim جداست (نه یک رشته‌ی واحد جدا‌شده با
        // کاما): چون context.User.Claims در PermissionAuthorizationHandler
        // یک لیست از Claim های مستقل با نوع "permission" را چک می‌کند —
        // این استاندارد رایج JWT برای نمایش «مجموعه‌ای از مقادیر» است (دقیقاً
        // مثل نحوه‌ی نمایش چند Role در بسیاری از سیستم‌های JWT دیگر).
        claims.AddRange(permissionCodes.Select(code => new Claim("permission", code)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_signingKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            claims: claims,
            expires: DateTime.UtcNow.Add(_accessTokenLifetime),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string GenerateRefreshTokenPlainText()
    {
        // چرا RandomNumberGenerator رمزنگاری‌محور (نه Random ساده): طبق
        // اصل امنیتی، مقادیر حساس (توکن‌ها) باید از یک منبع تصادفی
        // رمزنگاری‌محور (Cryptographically Secure) تولید شوند، نه Random
        // معمولی که قابل پیش‌بینی‌تر است.
        var randomBytes = RandomNumberGenerator.GetBytes(64);
        return Convert.ToBase64String(randomBytes);
    }

    public string HashRefreshToken(string plainTextToken)
    {
        // چرا SHA256 ساده اینجا کافی است (برخلاف BCrypt برای رمز عبور):
        // Refresh Token خودش از قبل یک رشته‌ی کاملاً تصادفی و بلند (نه یک
        // رمز عبور قابل‌حدس انتخابی کاربر) است؛ نیازی به کند-عمدی بودن
        // الگوریتم هش نیست، چون حمله‌ی Brute-force روی فضای این‌قدر بزرگ
        // (۶۴ بایت تصادفی) عملاً غیرممکن است، صرف‌نظر از سرعت الگوریتم هش.
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(plainTextToken));
        return Convert.ToHexString(bytes);
    }
}