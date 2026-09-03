using Erp.Api.Endpoints;
using Erp.Api.Middleware;
using Erp.Application;
using Erp.Application.Common.Behaviors;
using Erp.Application.Common.Interfaces;
using Erp.Shared.Authorization;
using Erp.Infrastructure.Licensing;
using Erp.Infrastructure.Persistence;
using Erp.Infrastructure.Persistence.Interceptors;
using Erp.Infrastructure.Persistence.Seed;
using Erp.Infrastructure.Services;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// =================================================================
// ۱. لایه‌ی میانی (MediatR) و اعتبارسنجی (FluentValidation)
// =================================================================
builder.Services.AddMediatR(cfg =>
{
    cfg.AddOpenBehavior(typeof(LoggingBehavior<,>)); // چرا اول از همه: می‌خواهیم حتی خطای Validation هم Log شود

    cfg.RegisterServicesFromAssembly(typeof(ApplicationAssemblyMarker).Assembly);
    // چرا ترتیب این سه Behavior حیاتی است (طبق تصمیمات این گفتگو):
    // ۱. Validation اول: ورودی نامعتبر را قبل از هر کاری رد می‌کند.
    // ۲. Transaction دوم: تراکنش دیتابیسی را فقط برای درخواست‌های معتبر باز می‌کند.
    // ۳. LicenseEnforcement سوم: چک پلن اشتراک، داخل همان تراکنش انجام می‌شود
    //    (اگر رد شد، هیچ تغییری در دیتابیس باقی نمی‌ماند).
    cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
    cfg.AddOpenBehavior(typeof(TransactionBehavior<,>));
    cfg.AddOpenBehavior(typeof(LicenseEnforcementBehavior<,>));
});

builder.Services.AddValidatorsFromAssembly(typeof(ApplicationAssemblyMarker).Assembly);

// =================================================================
// ۲. سرویس‌های هسته‌ای و زیرساختی
// =================================================================

// چرا AddHttpContextAccessor لازم است: پیش‌نیاز مستقیم JwtTenantProvider و
// JwtCurrentUserService (پایین همین بخش) — این دو سرویس برای خواندن Claim
// های JWT کاربر جاری، به HttpContext درخواست فعلی نیاز دارند.
builder.Services.AddHttpContextAccessor();

// ⚠️ اصلاح حیاتی این نسخه: جایگزینی پیاده‌سازی‌های موقت با نسخه‌ی واقعی.
// چرا این تغییر همین الان ضروری بود: بدون آن، سناریوی «انتخاب شرکت» که در
// همین گفتگو ساختیم عملاً کار نمی‌کرد — TemporaryTenantProvider همیشه
// Guid.Empty برمی‌گرداند، پس فیلتر چندمستأجری هرگز رکورد واقعی هیچ شرکتی
// را (برای کاربر واقعاً لاگین‌شده) برنمی‌گرداند.
builder.Services.AddScoped<ITenantProvider, JwtTenantProvider>();
builder.Services.AddScoped<ICurrentUserService, JwtCurrentUserService>();

builder.Services.AddScoped<IPasswordHasher, BCryptPasswordHasher>();
builder.Services.AddScoped<ITokenService, JwtTokenService>();

// چرا این دو سرویس تا الان ثبت نشده بودند (رفع یک Gap): ILicenseValidationService
// و LicenseTokenValidator که برای صفحه‌ی /license ساختیم، هرگز در DI Container
// ثبت نشده بودند — بدون این خطوط، ApplyLicenseHandler موقع اجرا با خطای
// "Unable to resolve service" مواجه می‌شد.
builder.Services.AddScoped<LicenseTokenValidator>();
builder.Services.AddScoped<ILicenseValidationService, LicenseValidationService>();

builder.Services.AddScoped<IResourceAccessChecker, ResourceAccessChecker>();

builder.Services.AddMemoryCache();
// =================================================================
// ۳. دیتابیس و ذخیره‌سازی (PostgreSQL + Interceptor)
// =================================================================
builder.Services.AddDbContext<ErpDbContext>((serviceProvider, options) =>
{
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        npgsqlOptions => npgsqlOptions.EnableRetryOnFailure()
    );
    options.AddInterceptors(
        serviceProvider.GetRequiredService<AuditableEntitySaveChangesInterceptor>()
    );
});

builder.Services.AddScoped<IApplicationDbContext>(provider =>
    provider.GetRequiredService<ErpDbContext>());

builder.Services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<ErpDbContext>());

builder.Services.AddScoped<AuditableEntitySaveChangesInterceptor>();

// =================================================================
// ۴. امنیت: احراز هویت (JWT) و مجوزدهی (Authorization)
// =================================================================
var jwtSigningKey = builder.Configuration["Jwt:SigningKey"]
    ?? throw new InvalidOperationException(
        "Jwt:SigningKey در پیکربندی یافت نشد. آن را در appsettings.Development.json یا User Secrets اضافه کنید.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSigningKey)),
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
builder.Services.AddAuthorization();

// =================================================================
// ۵. مدیریت خطاهای سراسری
// =================================================================
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// =================================================================
// ۶. مستندسازی API (Scalar) و CORS
// =================================================================
builder.Services.AddOpenApi();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowBlazorClient", policy =>
    {
        policy.WithOrigins("https://localhost:7001")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// =================================================================
// ۷. ساخت Pipeline پردازش درخواست‌ها
// =================================================================
var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ErpDbContext>();
    await CorePermissionSeeder.SeedAsync(dbContext);
    await InventoryPermissionSeeder.SeedAsync(dbContext);
    // ⬅️ این خط جدید، همیشه آخرین قدم Seed باشد — بعد از این‌که تمام
    // Permission های تمام ماژول‌ها (فعلی و آینده) Seed شدند.
    await SystemRolePermissionSyncer.SyncAsync(dbContext);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
    app.MapGet("/", () => Results.Redirect("/scalar/v1")).ExcludeFromDescription();
}

// ⚠️ اصلاح حیاتی این نسخه: ترتیب صحیح Middleware، طبق مستندات رسمی ASP.NET Core.
// چرا نسخه‌ی قبلی اشتباه بود: UseExceptionHandler دو بار صدا زده شده بود
// (بی‌فایده) و UseHttpsRedirection به‌طور کامل حذف شده بود — بدون آن،
// درخواست‌های HTTP (نه HTTPS) بدون هیچ هدایت امنیتی خودکاری پردازش می‌شدند.
app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseRouting();
// چرا UseCors دقیقاً اینجا (بعد از UseRouting، قبل از Authentication): طبق
// مستندات رسمی ASP.NET Core — Middleware CORS برای تصمیم‌گیری دقیق (در
// صورت استفاده از [EnableCors] روی یک Endpoint خاص در آینده)، نیاز دارد
// بداند درخواست قرار است به کدام Endpoint برود؛ این اطلاعات فقط بعد از
// UseRouting در دسترس است.
app.UseCors("AllowBlazorClient");
app.UseAuthentication();
app.UseAuthorization();

// =================================================================
// ۸. تعریف Endpointهای برنامه
// =================================================================
app.MapTenantEndpoints();
app.MapAuthEndpoints();
app.MapUserEndpoints();
app.MapInventoryEndpoints();
// ⚠️ اصلاح حیاتی این نسخه: این دو خط قبلاً کاملاً فراموش شده بودند — بدون
// آن‌ها، تمام کاری که برای مدیریت نقش‌ها (سناریوی قبلی) و لایسنسینگ
// (سناریوی قبل‌ترش) کدنویسی کردیم، هیچ‌وقت واقعاً از طریق HTTP در دسترس نبود.
app.MapRoleEndpoints();
app.MapLicensingEndpoints();

app.MapGet("/health", () => Results.Ok(new
{
    Status = "API is running successfully!",
    Timestamp = DateTime.UtcNow
}))
.WithName("HealthCheck")
.WithTags("System")
.ExcludeFromDescription();

app.Run();