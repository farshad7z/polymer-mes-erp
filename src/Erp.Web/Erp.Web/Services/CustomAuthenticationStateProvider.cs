using Microsoft.AspNetCore.Components.Authorization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Erp.Web.Services;

/// <summary>
/// به Blazor می‌گوید «کاربر جاری کیست» — بر اساس Access Token ذخیره‌شده در
/// مرورگر. این کلاس پایه‌ی کارکرد [Authorize] و AuthorizeView در کل Erp.Web است.
/// </summary>
/// <remarks>
/// چرا این کلاس لازم است (مفهوم پایه Blazor Authentication): Blazor به‌خودی‌خود
/// نمی‌داند JWT چیست یا چطور باید Claim های آن را بخواند — AuthenticationStateProvider
/// دقیقاً همان قرارداد رسمی فریمورک برای پاسخ به سوال «کاربر کیست و چه
/// نقش/دسترسی‌هایی دارد» است؛ کامپوننت‌هایی مثل &lt;AuthorizeView&gt; مستقیم
/// از این کلاس می‌خوانند.
///
/// چرا خود Claim ها مستقیم از داخل توکن Decode می‌شوند (نه یک درخواست جدا
/// به سرور برای گرفتن پروفایل کاربر): طبق طراحی JWT Stateless کل این
/// پروژه (سند ۲) — تمام اطلاعات لازم (UserId، TenantId، Permission ها) از
/// قبل داخل خود توکن هستند؛ درخواست اضافه به سرور فقط برای خواندن همین
/// اطلاعات، تکرار بی‌فایده‌ی کار است.
/// </remarks>
public sealed class CustomAuthenticationStateProvider(IAuthTokenStore tokenStore) : AuthenticationStateProvider
{
    /// <summary>
    /// یک کاربر «ناشناس» ثابت — برای زمانی که هیچ توکن معتبری در دسترس نیست.
    /// </summary>
    private static readonly ClaimsPrincipal AnonymousUser = new(new ClaimsIdentity());

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var (accessToken, _) = await tokenStore.GetTokensAsync();

        if (string.IsNullOrWhiteSpace(accessToken))
            return new AuthenticationState(AnonymousUser);

        try
        {
            var handler = new JwtSecurityTokenHandler();
            var jwtToken = handler.ReadJwtToken(accessToken);

            // چرا اینجا امضای توکن دوباره Verify نمی‌شود (فقط Decode ساده):
            // این توکن همان لحظه که از سرور دریافت شده (بعد از Login موفق)
            // قابل‌اعتماد است؛ Verify واقعی امضا فقط سمت Erp.Api (که کلید
            // امضا را دارد) معنا دارد، نه اینجا در مرورگر کاربر — مرورگر
            // فقط برای «نمایش» اطلاعات (مثلاً اسم کاربر تو منو) این Claim
            // ها را می‌خواند؛ تصمیم واقعی Authorization همیشه سمت سرور

            // (PermissionAuthorizationHandler) دوباره چک می‌شود.
            if (jwtToken.ValidTo < DateTime.UtcNow)
            {
                // توکن منقضی شده — چرا اینجا کاربر را «ناشناس» برمی‌گردانیم
                // به‌جای تلاش خودکار برای Refresh: منطق Refresh باید صریح
                // و در یک نقطه‌ی مشخص (مثلاً یک HttpClient Handler، که در
                // فایل‌های بعدی می‌سازیم) انجام شود، نه پنهان داخل این
                // متد که مسئولیتش فقط «خواندن وضعیت فعلی» است.
                return new AuthenticationState(AnonymousUser);
            }

            var identity = new ClaimsIdentity(jwtToken.Claims, authenticationType: "jwt");
            var user = new ClaimsPrincipal(identity);

            return new AuthenticationState(user);
        }
        catch
        {
            // چرا هر خطای Decode (توکن دستکاری‌شده یا فرمت نامعتبر) به‌سادگی
            // «کاربر ناشناس» تفسیر می‌شود: امن‌ترین رفتار پیش‌فرض — به‌جای
            // این‌که کل صفحه با یک Exception خراب شود، کاربر صرفاً به صفحه

            // لاگین هدایت می‌شود.
            return new AuthenticationState(AnonymousUser);
        }
    }

    /// <summary>
    /// باید بعد از هر Login/Logout موفق صدا زده شود تا کل UI (منو، دکمه‌های
    /// Authorize) بلافاصله با وضعیت جدید هماهنگ شود.
    /// </summary>
    public void NotifyUserChanged()
    {
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
    }
}