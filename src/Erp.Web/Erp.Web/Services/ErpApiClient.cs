using System.Net.Http.Headers;

namespace Erp.Web.Services;

/// <summary>
/// یک Wrapper حول HttpClient که به‌طور خودکار Access Token را به هر
/// درخواست اضافه می‌کند و در صورت انقضا، خودکار آن را Refresh می‌کند.
/// </summary>
/// <remarks>
/// چرا این کلاس لازم است (به‌جای استفاده مستقیم از HttpClient تزریق‌شده در
/// هر Component): بدون این لایه‌ی میانی، هر صفحه‌ی Blazor که به API نیاز
/// دارد باید دستی هدر Authorization را بسازد و منطق Refresh را تکرار کند —
/// دقیقاً همان تکرار کدی که سعی کردیم در سراسر این پروژه (با Behavior های
/// MediatR) حذف کنیم؛ این کلاس همان نقش را برای سمت Blazor ایفا می‌کند.
///
/// سناریوی خودکارسازی Refresh: اگر یک درخواست با 401 Unauthorized برگردد
/// (یعنی Access Token منقضی شده)، این کلاس خودکار تلاش می‌کند با
/// RefreshTokenCommand یک توکن جدید بگیرد و همان درخواست اصلی را یک‌بار
/// دیگر با توکن جدید تکرار کند — کاربر اصلاً متوجه این اتفاق پشت‌صحنه
/// نمی‌شود، مگر این‌که Refresh Token هم منقضی/نامعتبر باشد (که آن‌جا واقعاً
/// باید به صفحه‌ی Login هدایت شود).
/// </remarks>
public sealed class ErpApiClient(
    HttpClient httpClient,
    IAuthTokenStore tokenStore,
    CustomAuthenticationStateProvider authStateProvider)
{
    public async Task<HttpResponseMessage> PostAsync<TRequest>(string requestUri, TRequest body)
    {
        await AttachAccessTokenAsync();
        var response = await httpClient.PostAsJsonAsync(requestUri, body);

        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            var refreshed = await TryRefreshTokenAsync();
            if (refreshed)
            {
                // چرا درخواست از نو ساخته می‌شود (نه فقط دوباره Send می‌شود):
                // یک HttpRequestMessage در .NET فقط یک‌بار قابل ارسال است —
                // تلاش برای Send مجدد همان شیء، یک InvalidOperationException می‌دهد.
                await AttachAccessTokenAsync();
                response = await httpClient.PostAsJsonAsync(requestUri, body);
            }
        }

        return response;
    }

    public async Task<HttpResponseMessage> GetAsync(string requestUri)
    {
        await AttachAccessTokenAsync();
        var response = await httpClient.GetAsync(requestUri);

        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            var refreshed = await TryRefreshTokenAsync();
            if (refreshed)
            {
                await AttachAccessTokenAsync();
                response = await httpClient.GetAsync(requestUri);
            }
        }

        return response;
    }

    public async Task<HttpResponseMessage> PutAsync<TRequest>(string requestUri, TRequest body)
    {
        await AttachAccessTokenAsync();
        var response = await httpClient.PutAsJsonAsync(requestUri, body);

        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            var refreshed = await TryRefreshTokenAsync();
            if (refreshed)
            {
                await AttachAccessTokenAsync();
                response = await httpClient.PutAsJsonAsync(requestUri, body);
            }
        }

        return response;
    }

    private async Task AttachAccessTokenAsync()
    {
        var (accessToken, _) = await tokenStore.GetTokensAsync();

        httpClient.DefaultRequestHeaders.Authorization = string.IsNullOrWhiteSpace(accessToken)
            ? null
            : new AuthenticationHeaderValue("Bearer", accessToken);
    }

    /// <summary>
    /// تلاش برای گرفتن یک Access Token جدید با استفاده از Refresh Token ذخیره‌شده.
    /// </summary>
    /// <returns>true اگر موفق بود؛ false اگر Refresh Token هم نامعتبر بود (کاربر باید دوباره لاگین کند).</returns>
    private async Task<bool> TryRefreshTokenAsync()
    {
        var (_, refreshToken) = await tokenStore.GetTokensAsync();

        if (string.IsNullOrWhiteSpace(refreshToken))
            return false;

        // چرا اینجا مستقیم httpClient.PostAsJsonAsync زده می‌شود (نه از طریق
        // متد PostAsync همین کلاس): تا از یک حلقه‌ی بی‌نهایت احتمالی
        // جلوگیری شود — اگر خود درخواست Refresh هم 401 بگیرد و دوباره
        // بخواهد Refresh کند، این بی‌نهایت تکرار می‌شد.
        var response = await httpClient.PostAsJsonAsync(
            "/api/v1/auth/refresh-token", new { RefreshTokenPlainText = refreshToken });

        if (!response.IsSuccessStatusCode)
        {
            // چرا توکن‌های قدیمی پاک می‌شوند: طبق سناریوی سرقت توکن
            // (RefreshTokenHandler سمت سرور)، اگر این درخواست شکست بخورد،
            // یعنی Refresh Token دیگر معتبر نیست (یا سرقت تشخیص داده شده و

            // همه‌چیز باطل شده) — نگه‌داشتن توکن‌های بی‌فایده در مرورگر
            // فقط باعث تلاش‌های ناموفق بیشتر می‌شود.
            await tokenStore.ClearTokensAsync();
            authStateProvider.NotifyUserChanged();
            return false;
        }

        var result = await response.Content.ReadFromJsonAsync<RefreshTokenApiResponse>();
        if (result is null) return false;

        await tokenStore.SaveTokensAsync(result.AccessToken, result.RefreshToken);
        authStateProvider.NotifyUserChanged();

        return true;
    }

    private sealed record RefreshTokenApiResponse(string AccessToken, string RefreshToken);
}