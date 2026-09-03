// ================================================================
// اضافه کردن فضای نام برای Authorization مبتنی بر Permission
// ================================================================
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

// ================================================================
// تنظیمات فرهنگ (Culture) برای پشتیبانی از فرمت فارسی
// ================================================================
// چرا این تنظیم لازم است (پاسخ به درخواست «همه چیز فارسی بشه»): بدون
// تنظیم صریح CultureInfo، فرمت پیش‌فرض تاریخ/عدد (مثلاً در MudTable که
// context.AppliedAt.ToString(...) صدا می‌زند، یا در خود Blazor DataAnnotations)
// از فرهنگ سیستم‌عامل سرور می‌آید که ممکن است en-US باشد — این تنظیم صریح
// تضمین می‌کند صرف‌نظر از تنظیمات سرور، همیشه فرمت فارسی/ایرانی استفاده شود.
var supportedCulture = new CultureInfo("fa-IR");
CultureInfo.DefaultThreadCurrentCulture = supportedCulture;
CultureInfo.DefaultThreadCurrentUICulture = supportedCulture;

// ================================================================
// ثبت سرویس‌های Blazor (Razor Components)
// ================================================================
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents(); // طبق Render Mode Auto سند ۱

// ================================================================
// ثبت سرویس‌های UI (MudBlazor)
// ================================================================
builder.Services.AddMudServices();

// ================================================================
// ثبت HttpClient برای ارتباط با Erp.Api
// ================================================================
// چرا BaseAddress اینجا از appsettings خوانده می‌شود (نه Hardcode):
// آدرس API بین محیط توسعه محلی و Production متفاوت خواهد بود.
builder.Services.AddHttpClient<ErpApiClient>(client =>
{
    client.BaseAddress = new Uri(
        builder.Configuration["ErpApi:BaseUrl"] ?? "https://localhost:7000");
});

// ================================================================
// ثبت سرویس‌های Authentication و Authorization
// ================================================================

// --- Authentication State ---
builder.Services.AddScoped<IAuthTokenStore, ProtectedLocalStorageTokenStore>();
builder.Services.AddScoped<CustomAuthenticationStateProvider>();
builder.Services.AddScoped<IInventoryService, InventoryService>();

// چرا این خط لازم است (استاندارد رسمی Blazor): تا خود فریمورک بداند وقتی
// یک کامپوننت AuthenticationStateProvider را (به‌صورت نوع پایه) درخواست
// می‌کند، دقیقاً کدام پیاده‌سازی را بدهد.
builder.Services.AddScoped<AuthenticationStateProvider>(
    provider => provider.GetRequiredService<CustomAuthenticationStateProvider>());

// --- Authorization مبتنی بر Permission (طبق سند ۲، بخش ۸) ---
// ⚠️ این دو خط برای فعال‌سازی سیستم Authorization مبتنی بر Permission
// در Erp.Web ضروری هستند. بدون آن‌ها، <AuthorizeView Policy="..."> و
// [Authorize(Policy = "...")] کار نمی‌کنند.
//
// چرا این کد عیناً مثل Erp.Api است (بدون تغییر):
// PermissionAuthorizationHandler فقط ClaimsPrincipal کاربر را می‌خواند
// (نه دیتابیس)، و ClaimsPrincipal در Erp.Web از همان JWT (که
// CustomAuthenticationStateProvider decode می‌کند) می‌آید که شامل همان
// permission Claimهاست — پس این منطق بدون هیچ تغییری، عیناً در Erp.Web
// هم درست کار می‌کند.
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();

// این خط از قبل وجود دارد و دست نخورده می‌ماند:
builder.Services.AddAuthorizationCore();

// --- Cascade Authentication State برای کل برنامه ---
builder.Services.AddCascadingAuthenticationState();

// ================================================================
// ثبت سرویس‌های Business (Features)
// ================================================================
builder.Services.AddScoped<IRoleService, RoleService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<ILicensingService, LicensingService>();
builder.Services.AddScoped<IThemeModeStore, ProtectedLocalStorageThemeModeStore>();

// ================================================================
// ساخت و پیکربندی Pipeline درخواست‌های HTTP
// ================================================================
var app = builder.Build();

// ================================================================
// Middleware Pipeline
// ================================================================

// --- محیط Development ---
if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // مقدار پیش‌فرض HSTS 30 روز است. در صورت نیاز می‌توانید این مقدار را تغییر دهید.
    app.UseHsts();
}

// --- مدیریت خطاهای Status Code (مانند 404) ---
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

// --- HSTS و Redirection به HTTPS ---
app.UseHttpsRedirection();

// --- محافظت در برابر حملات CSRF (برای فرم‌های Blazor) ---
app.UseAntiforgery();

// --- ارائه فایل‌های استاتیک (wwwroot) ---
app.MapStaticAssets();

// --- نقشه‌برداری (Mapping) کامپوننت‌های Razor ---
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    // ================================================================
    // ⚠️ AddAdditionalAssemblies برای Erp.Web.Client
    // ================================================================
    // چرا این خط ممکن است لازم باشد: اگر کامپوننت‌های Blazor WebAssembly
    // در پروژه‌ی Erp.Web.Client تعریف شده‌اند و می‌خواهید در این اپلیکیشن
    // (Blazor Server) از آن‌ها استفاده کنید، باید اسمبلی آن‌ها را به‌صورت
    // صریح به برنامه معرفی کنید.
    //
    // در پروژه‌های جدید Blazor Web App (با قالب Auto)، این خط معمولاً
    // توسط تمپلیت به‌صورت خودکار اضافه می‌شود. اگر پروژه‌ی Erp.Web.Client
    // دارید و از Render Mode Auto استفاده می‌کنید، این خط را فعال کنید:
    // .AddAdditionalAssemblies(typeof(Erp.Web.Client._Imports).Assembly)
    //
    // در غیر این صورت (اگر فقط از Server Mode استفاده می‌کنید)،
    // این خط را کامنت بگذارید یا حذف کنید.
    // ================================================================
    ;

// ================================================================
// اجرای برنامه
// ================================================================
app.Run();