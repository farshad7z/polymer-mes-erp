using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace Erp.Web.Services;

/// <summary>
/// پیاده‌سازی IAuthTokenStore با استفاده از ProtectedLocalStorage — سرویس
/// رسمی ASP.NET Core برای ذخیره‌ی امن و رمزنگاری‌شده‌ی داده در مرورگر.
/// </summary>
/// <remarks>
/// چرا LocalStorage (نه SessionStorage): تا کاربر بعد از بستن و باز کردن
/// مرورگر هم لاگین بماند (تجربه‌ی کاربری رایج «مرا به خاطر بسپار») —
/// SessionStorage با بسته‌شدن Tab پاک می‌شود.
///
/// چرا "erp_" پیشوند کلیدهاست: در صورتی که در آینده کتابخانه‌های دیگری هم
/// از LocalStorage همین مرورگر استفاده کنند، جلوگیری از تداخل نام کلید.
/// </remarks>
public sealed class ProtectedLocalStorageTokenStore(ProtectedLocalStorage protectedLocalStorage)
    : IAuthTokenStore
{
    private const string AccessTokenKey = "erp_access_token";
    private const string RefreshTokenKey = "erp_refresh_token";

    public async Task SaveTokensAsync(string accessToken, string refreshToken)
    {
        await protectedLocalStorage.SetAsync(AccessTokenKey, accessToken);
        await protectedLocalStorage.SetAsync(RefreshTokenKey, refreshToken);
    }

    public async Task<(string? AccessToken, string? RefreshToken)> GetTokensAsync()
    {
        try
        {
            var accessResult = await protectedLocalStorage.GetAsync<string>(AccessTokenKey);
            var refreshResult = await protectedLocalStorage.GetAsync<string>(RefreshTokenKey);

            return (
                accessResult.Success ? accessResult.Value : null,
                refreshResult.Success ? refreshResult.Value : null
            );
        }
        catch (InvalidOperationException)
        {
            // چرا این Exception اینجا گرفته و نادیده گرفته می‌شود: طبق
            // مستندات رسمی Blazor، فراخوانی JS Interop حین Prerendering
            // (قبل از برقراری کامل اتصال) یک InvalidOperationException
            // می‌اندازد؛ در این لحظه‌ی خاص از چرخه‌ی رندر، مقدار خالی
            // (کاربر هنوز لاگین تشخیص داده نشده) کاملاً قابل‌قبول است —
            // بلافاصله بعد از تکمیل اتصال، این متد دوباره با موفقیت
            // فراخوانی خواهد شد.
            return (null, null);
        }
    }

    public async Task ClearTokensAsync()
    {
        await protectedLocalStorage.DeleteAsync(AccessTokenKey);
        await protectedLocalStorage.DeleteAsync(RefreshTokenKey);
    }
}