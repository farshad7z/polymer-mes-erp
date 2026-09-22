using Erp.Shared.Authorization;
using Erp.Web.Components;
using Erp.Web.Features.Core.Licensing;
using Erp.Web.Features.Core.Roles;
using Erp.Web.Features.Core.Users;
using Erp.Web.Features.Inventory;
using Erp.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using MudBlazor.Services;
using System.Globalization;

var builder = WebApplication.CreateBuilder(args);

// ============================================================================
// 1. تنظیمات فرهنگ محلی (Localization & Culture)
// ============================================================================
// تنظیم فرهنگ پیش‌فرض به فارسی (fa-IR) جهت یکسان‌سازی فرمت تاریخ، اعداد و 
// اعتبارسنجی‌های DataAnnotations در سطح سرور و کلاینت (به‌ویژه در کامپوننت‌های MudBlazor).
var supportedCulture = new CultureInfo("fa-IR");
CultureInfo.DefaultThreadCurrentCulture = supportedCulture;
CultureInfo.DefaultThreadCurrentUICulture = supportedCulture;

// ============================================================================
// 2. ثبت سرویس‌های اصلی Blazor و رابط کاربری (UI & Framework Services)
// ============================================================================
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();

// ثبت سرویس‌های کتابخانه MudBlazor برای مدیریت کامپوننت‌های UI
builder.Services.AddMudServices();

// ============================================================================
// 3. پیکربندی زیرساخت ارتباطی (HTTP Clients)
// ============================================================================
// ثبت سرویس ارتباط با API مرکزی با خواندن آدرس پایه از تنظیمات برنامه
builder.Services.AddHttpClient<ErpApiClient>(client =>
{
    client.BaseAddress = new Uri(
        builder.Configuration["ErpApi:BaseUrl"] ?? "http://localhost:9100");
});

// ============================================================================
// 4. ثبت سرویس‌های احراز هویت و مجوز دسترسی (Auth & Permissions)
// ============================================================================
// مدیریت توکن‌ها و وضعیت احراز هویت کاربر
builder.Services.AddScoped<IAuthTokenStore, ProtectedLocalStorageTokenStore>();
builder.Services.AddScoped<CustomAuthenticationStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(
    provider => provider.GetRequiredService<CustomAuthenticationStateProvider>());


// ثبت سرویس‌های پایه احراز هویت ASP.NET Core (الزامی برای مدهای امنیتی)
// 🛠️ اصلاح این خط: تعیین یک طرح پیش‌فرض برای جلوگیری از خطای No authenticationScheme was specified
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = "CustomCookieOrBearer";
    options.DefaultChallengeScheme = "CustomCookieOrBearer";
})
.AddCookie("CustomCookieOrBearer", options =>
{
    // ================================================================
    // ⚠️ رفع باگ حیاتی — تفکیک رفتار API از صفحات Blazor
    // ================================================================
    // این کد قلب مشکل «NotFound به‌جای Login» در Blazor است.
    //
    // چرا این تفکیک ضروری است:
    //
    // • برای API (/api/*):
    //   درخواست‌ها از Fetch/XHR می‌آیند. کلاینت خودش می‌داند
    //   با 401 چه کند (رفرش توکن، نمایش خطا، هدایت به Login).
    //   پس برگرداندن 401 درست است.
    //
    // • برای صفحات Blazor (بقیه مسیرها):
    //   درخواست از مرورگر کاربر می‌آید که نمی‌داند با 401 چه کند.
    //   اگر 401 برگردانیم، Middleware زیر (UseStatusCodePages)
    //   آن را به /not-found هدایت می‌کند و کاربر صفحه‌ی
    //   «یافت نشد» می‌بیند به‌جای فرم Login.
    //
    // راه‌حل: برای صفحات Blazor، ریدایرکت HTTP 302 به /login
    // با پارامتر returnUrl انجام می‌شود.
    //
    // ⚠️ این تغییر با هیچ‌کدام از تغییرات قبلی (حذف
    // BlazorDisableThrowNavigationException، prerender: false،
    // @rendermode InteractiveServer) تداخل ندارد — همه‌ی آن‌ها
    // لازم بودند ولی کافی نبودند. این تکه‌ی گم‌شده‌ی پازل است.
    // ================================================================
    options.Events.OnRedirectToLogin = context =>
    {
        // بررسی اینکه درخواست به API است یا صفحه‌ی Blazor
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            // ============================================================
            // مسیر API → کد 401 (رفتار استاندارد REST)
            // ============================================================
            // کلاینت (ErpApiClient) خودش 401 را می‌گیرد و توکن را
            // رفرش می‌کند یا کاربر را به Login هدایت می‌کند.
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        }
        else
        {
            // ============================================================
            // مسیر صفحه‌ی Blazor → ریدایرکت HTTP 302 به Login
            // ============================================================
            // این رفتار درست برای مرورگر است: کاربر به‌جای دیدن
            // صفحه‌ی NotFound، مستقیم به فرم Login می‌رود.
            var returnUrl = Uri.EscapeDataString(
                context.Request.Path + context.Request.QueryString);
            context.Response.Redirect($"/login?returnUrl={returnUrl}");
        }

        return Task.CompletedTask;
    };
});

// مکانیزم ارزیابی دسترسی مبتنی بر سطح دسترسی (Permission-based Authorization)
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
builder.Services.AddAuthorizationCore();

// فعال‌سازی حالت آبشاری (Cascading) برای دسترسی به State کاربر در کامپوننت‌ها
builder.Services.AddCascadingAuthenticationState();

// ============================================================================
// 5. ثبت سرویس‌های تجاری ماژول‌ها (Business Features)
// ============================================================================
builder.Services.AddScoped<IRoleService, RoleService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<ILicensingService, LicensingService>();
builder.Services.AddScoped<IInventoryService, InventoryService>();
builder.Services.AddScoped<IThemeModeStore, ProtectedLocalStorageThemeModeStore>();

var app = builder.Build();

// ============================================================================
// 6. پیکربندی خط لوله درخواست‌های HTTP (Middleware Pipeline)
// ============================================================================

if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging();
}
else
{
    // مدیریت متمرکز خطاها در محیط عملیاتی و فعال‌سازی HSTS
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

// مدیریت کدهای وضعیت HTTP (مانند بازنویسی مسیر خطاهای 404)
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

// هدایت خودکار ترافیک HTTP به HTTPS
app.UseHttpsRedirection();

// ارائه فایل‌های استاتیک پوشه wwwroot
app.MapStaticAssets();

// فعال‌سازی میان‌افزارهای احراز هویت و مجوز دسترسی (ترتیب این دو حیاتی است)
app.UseAuthentication();
app.UseAuthorization();

// محافظت در برابر آسیب‌پذیری جعل درخواست بین‌سایتی (CSRF)
app.UseAntiforgery();

// ============================================================================
// 7. نقشه‌برداری مسیر روتینگ کامپوننت‌های Blazor
// ============================================================================
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode();

app.Run();