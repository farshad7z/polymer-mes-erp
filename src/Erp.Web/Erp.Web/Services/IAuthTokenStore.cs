namespace Erp.Web.Services;

/// <summary>
/// مسئول ذخیره و بازیابی امن توکن‌های احراز هویت در مرورگر کاربر.
/// </summary>
/// <remarks>
/// چرا این Interface لازم است (نه استفاده مستقیم از localStorage): طبق
/// راهنمای رسمی Blazor، دسترسی مستقیم به Browser Storage از طریق JS Interop
/// در طول Prerendering (قبل از این‌که اتصال SignalR/WASM کامل برقرار شود)
/// خطا می‌دهد. ProtectedLocalStorage (پیاده‌سازی این Interface) این مشکل
/// را با مدیریت صحیح چرخه‌ی حیات کامپوننت حل می‌کند و علاوه‌براین، محتوا
/// را رمزنگاری‌شده در مرورگر ذخیره می‌کند (نه متن خام).
/// </remarks>
public interface IAuthTokenStore
{
    Task SaveTokensAsync(string accessToken, string refreshToken);
    Task<(string? AccessToken, string? RefreshToken)> GetTokensAsync();
    Task ClearTokensAsync();
}