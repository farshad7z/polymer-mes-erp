namespace Erp.Web.Services;

/// <summary>
/// مسئول ذخیره و بازیابی ترجیح حالت نمایش (روشن/تاریک) کاربر در مرورگر.
/// </summary>
/// <remarks>
/// چرا این Interface دقیقاً از همون الگوی IAuthTokenStore پیروی می‌کنه
/// (نه یک راه‌حل متفاوت): طبق همون دلیل ProtectedLocalStorageTokenStore —
/// دسترسی مستقیم JS Interop حین Prerendering خطا می‌ده؛ این سرویس همون
/// مشکل رو برای «ترجیح Theme» هم حل می‌کنه، با همون مکانیزم امتحان‌پس‌داده.
/// </remarks>
public interface IThemeModeStore
{
    Task SaveIsDarkModeAsync(bool isDarkMode);
    Task<bool?> GetIsDarkModeAsync();
}