namespace Erp.Application.Common.Interfaces;

/// <summary>خروجی صدور یک جفت توکن (Access + Refresh) — طبق سند ۲، بخش ۵.</summary>
public sealed record TokenPair(string AccessToken, string RefreshTokenPlainText, DateTime RefreshTokenExpiresAtUtc);

/// <summary>
/// مسئول صدور JWT Access Token برای احراز هویت کاربران برنامه.
/// </summary>
/// <remarks>
/// ⚠️ این سرویس کاملاً مستقل و بی‌ربط به LicenseTokenValidator (سند ۱۴) است:
/// آن یکی برای اعتبارسنجی فایل‌های لایسنس آفلاین (امضای RSA نامتقارن) است؛
/// این یکی برای صدور توکن ورود روزمره‌ی کاربران برنامه است (می‌تواند از
/// یک کلید متقارن HMAC ساده‌تر استفاده کند، چون اینجا نیازی به توزیع کلید
/// عمومی به یک ابزار خارجی جدا نیست — همان سرور که توکن را صادر می‌کند،
/// خودش هم آن را تایید می‌کند).
/// </remarks>
public interface ITokenService
{

    /// <summary>
    /// یک Access Token برای کاربر مشخص صادر می‌کند.
    /// </summary>
    /// <param name="permissionCodes">
    /// لیست تمام Permission Code هایی که این کاربر (از طریق نقش‌هایش) دارد
    /// — طبق سند ۲ (بخش ۷ گفتگو)، این‌ها به‌صورت چند Claim مستقل داخل توکن
    /// قرار می‌گیرند تا PermissionAuthorizationHandler بتواند بدون Round-trip
    /// به دیتابیس، دسترسی را چک کند.
    /// </param>
    string GenerateAccessToken(Guid userId, Guid tenantId, IReadOnlyList<string> permissionCodes);

    /// <summary>
    /// یک Refresh Token تصادفی و امن تولید می‌کند — طبق سند ۲، بخش ۵،
    /// مقدار خام آن فقط یک‌بار به کاربر داده می‌شود، در دیتابیس فقط هش آن ذخیره می‌شود.
    /// </summary>
    string GenerateRefreshTokenPlainText();

    /// <summary>هش یک Refresh Token خام را برای ذخیره‌سازی امن در دیتابیس محاسبه می‌کند.</summary>
    string HashRefreshToken(string plainTextToken);
}