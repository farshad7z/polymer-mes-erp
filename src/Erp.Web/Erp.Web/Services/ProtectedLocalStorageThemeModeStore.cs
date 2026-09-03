using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace Erp.Web.Services;

public sealed class ProtectedLocalStorageThemeModeStore(ProtectedLocalStorage protectedLocalStorage)
    : IThemeModeStore
{
    private const string StorageKey = "pmes_theme_is_dark";

    public async Task SaveIsDarkModeAsync(bool isDarkMode)
    {
        await protectedLocalStorage.SetAsync(StorageKey, isDarkMode);
    }

    public async Task<bool?> GetIsDarkModeAsync()
    {
        try
        {
            var result = await protectedLocalStorage.GetAsync<bool>(StorageKey);
            // چرا null در حالت عدم موفقیت برگردانده می‌شه (نه false مستقیم):
            // تا فراخوان بتونه تفاوت «کاربر صریحاً Light رو انتخاب کرده»
            // رو از «هنوز هیچ انتخابی ثبت نشده، پیش‌فرض سیستم اعمال بشه» تشخیص بده.
            return result.Success ? result.Value : null;
        }
        catch (InvalidOperationException)
        {
            // طبق همون دلیل تکرارشونده در ProtectedLocalStorageTokenStore —
            // این خطا حین Prerendering طبیعیه.
            return null;
        }
    }
}