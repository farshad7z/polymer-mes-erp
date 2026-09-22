using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Domain.Entities.Core;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Erp.Application.Features.Core.Tenants.RegisterTenant;

/// <summary>
/// پردازشگر (Handler) برای <see cref="RegisterTenantCommand"/> — ثبت‌نام اولین شرکت
/// در سیستم (On-Premise تک‌شرکتی، طبق سند ۱۴).
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۲، بخش ۶، سناریو ۱ — تکمیل‌شده با سند ۱۴:</b></para>
///
/// <para><b>۱. سناریوی Business:</b></para>
/// این Handler مسئول ثبت‌نام اولین شرکت در سیستم است. طبق سند ۱۴، این پروژه یک نصب
/// On-Premise تک‌شرکتی است (هر <c>LicenseInstallation</c> دقیقاً یک Tenant دارد).
/// بنابراین این Endpoint فقط یک‌بار قابل استفاده است و پس از آن، باید از صفحه‌ی
/// ورود استفاده شود.
///
/// <para><b>۲. ⚠️ اصلاح امنیتی مهم (رفع Gap کشف‌شده):</b></para>
/// <list type="bullet">
/// <item>
/// <b>مشکل:</b> چون این Endpoint عمداً بدون <c>[Authorize]</c> است (کاربر اول هنوز
/// حسابی ندارد)، بدون چک اضافی، هر کسی می‌توانست بارها این Endpoint را صدا بزند
/// و شرکت‌های نامحدود بسازد. این یک <b>آسیب‌پذیری جدی</b> بود.
/// </item>
/// <item>
/// <b>راه‌حل:</b> قبل از هر عملیات دیگری (Query یا Side Effect)، بررسی می‌شود که
/// آیا هیچ Tenant دیگری در سیستم وجود دارد یا خیر.
/// </item>
/// <item>
/// <b>نکته‌ی حیاتی:</b> این چک باید <b>همیشه اولین کاری</b> باشد که این Handler
/// انجام می‌دهد — قبل از هر Query یا Side Effect دیگر.
/// </item>
/// </list>
///
/// <para><b>۳. جریان منطقی (Business Logic):</b></para>
/// <list type="number">
/// <item><b>بررسی وجود Tenant (امنیتی):</b> اگر هیچ Tenanti وجود نداشته باشد، ادامه می‌دهد.</item>
/// <item><b>بررسی یکتایی Subdomain:</b> با <c>AnyAsync</c> (اولین خط دفاعی).</item>
/// <item><b>ساخت Tenant:</b> با <see cref="Tenant.Create"/>.</item>
/// <item><b>ساخت زیرساخت لایسنسینگ:</b> <c>LicenseInstallation</c> و <c>LicenseClockAnchor</c>.</item>
/// <item><b>ساخت نقش Admin:</b> با تمام Permissionهای موجود سیستم.</item>
/// <item><b>ساخت اولین کاربر (Admin):</b> با رمز عبور هش‌شده.</item>
/// <item><b>اعطای دسترسی کامل به انبارها:</b> با <c>GrantAccessToAllWarehouses</c>.</item>
/// <item><b>اتصال کاربر به نقش Admin:</b> با <see cref="UserRole.Create"/>.</item>
/// <item><b>ذخیره‌سازی اتمیک:</b> در یک <c>SaveChangesAsync</c> واحد.</item>
/// <item><b>صدور توکن:</b> AccessToken و RefreshToken.</item>
/// </list>
///
/// <para><b>۴. ⚠️ اصلاح این گفتگو — رفع هشدار CA1848:</b></para>
/// به‌جای <c>logger.LogWarning(...)</c> که آرگومان‌ها را حتی در صورت غیرفعال
/// بودن Log Level ارزیابی می‌کند، از <b>Source Generator</b> (<c>[LoggerMessage]</c>)
/// استفاده شده است. پیاده‌سازی این متدها در کلاس
/// <see cref="RegisterTenantLogs"/> به‌صورت <c>partial</c> تعریف شده است.
///
/// <para><b>۵. امنیت و مجوزها:</b></para>
/// <list type="bullet">
/// <item>این Endpoint <b>عمداً بدون <c>[Authorize]</c></b> است (کاربر اول هنوز حسابی ندارد).</item>
/// <item>امنیت از طریق <b>چک وجود Tenant</b> در ابتدای Handler تضمین می‌شود.</item>
/// <item>پس از ثبت‌نام اولیه، این Endpoint دیگر قابل استفاده نیست.</item>
/// </list>
///
/// <para><b>۶. Edge Cases پوشش‌داده‌شده:</b></para>
/// <list type="bullet">
/// <item><b>Tenant قبلاً وجود دارد:</b> خطای «این سیستم قبلاً برای یک شرکت راه‌اندازی شده است...»</item>
/// <item><b>Subdomain تکراری:</b> خطای «این زیردامنه قبلاً استفاده شده است.»</item>
/// <item><b>Race Condition روی Subdomain:</b> با <c>try-catch DbUpdateException</c> مدیریت می‌شود.</item>
/// <item><b>هیچ Permissionی در سیستم Seed نشده باشد:</b> هشدار لاگ می‌شود (Admin بدون Permission ساخته می‌شود).</item>
/// <item><b>خطا در هش رمز عبور:</b> با <c>try-catch</c> مدیریت می‌شود و پیام خطای مناسب برگردانده می‌شود.</item>
/// <item><b>خطا در تولید توکن:</b> با <c>try-catch</c> مدیریت می‌شود و پیام خطای مناسب برگردانده می‌شود.</item>
/// </list>
/// </remarks>
public sealed class RegisterTenantHandler(
    IApplicationDbContext dbContext,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    ILogger<RegisterTenantHandler> logger
) : IRequestHandler<RegisterTenantCommand, Result<RegisterTenantResponse>>
{
    /// <summary>
    /// اجرای منطق ثبت‌نام اولین شرکت در سیستم.
    /// </summary>
    /// <param name="request">دستور (Command) حاوی اطلاعات شرکت و کاربر ادمین.</param>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="Result{T}.Success"/> با <see cref="RegisterTenantResponse"/>
    /// شامل شناسه‌های Tenant و Admin و توکن‌ها.
    /// در صورت شکست: <see cref="Result{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    public async Task<Result<RegisterTenantResponse>> Handle(
        RegisterTenantCommand request,
        CancellationToken cancellationToken)
    {
        // ================================================================
        // مرحله ۱: بررسی امنیتی — آیا Tenant دیگری وجود دارد؟
        // ================================================================
        // ⚠️ این چک باید همیشه اولین کاری باشد که این Handler انجام می‌دهد.
        // طبق سند ۱۴ (نصب On-Premise تک‌شرکتی)، هر LicenseInstallation
        // دقیقاً یک Tenant دارد. بنابراین این Endpoint فقط یک‌بار قابل
        // استفاده است.
        //
        // بدون این چک، هر کسی می‌توانست بارها این Endpoint را صدا بزند و
        // شرکت‌های نامحدود بسازد — یک آسیب‌پذیری جدی.
        // ================================================================
        var anyTenantExists = await dbContext.Tenants
            .AnyAsync(cancellationToken);

        if (anyTenantExists)
        {
            RegisterTenantLogs.RegisterAttemptOnInitializedSystem(logger, request.Subdomain);

            return Result<RegisterTenantResponse>.Failure(
                "این سیستم قبلاً برای یک شرکت راه‌اندازی شده است. برای ورود، به صفحه‌ی ورود مراجعه کنید.");
        }

        // ================================================================
        // مرحله ۲: بررسی یکتایی Subdomain (اولین خط دفاعی)
        // ================================================================
        var normalizedSubdomain = request.Subdomain.ToLowerInvariant();

        var subdomainTaken = await dbContext.Tenants
            .AnyAsync(t => t.Subdomain == normalizedSubdomain, cancellationToken);

        if (subdomainTaken)
        {
            RegisterTenantLogs.DuplicateSubdomainAttempt(logger, normalizedSubdomain);

            return Result<RegisterTenantResponse>.Failure("این زیردامنه قبلاً استفاده شده است.");
        }

        // ================================================================
        // مرحله ۳: ساخت Tenant
        // ================================================================
        var tenant = Tenant.Create(
            request.CompanyName,
            request.Subdomain,
            request.DefaultCurrencyCode);

        dbContext.Tenants.Add(tenant);

        // ================================================================
        // مرحله ۴: ساخت زیرساخت لایسنسینگ (طبق سند ۱۴)
        // ================================================================
        var licenseInstallation = LicenseInstallation.Create(tenant.Id);
        dbContext.LicenseInstallations.Add(licenseInstallation);

        var clockAnchor = LicenseClockAnchor.CreateInitial(tenant.Id);
        dbContext.LicenseClockAnchors.Add(clockAnchor);

        // ================================================================
        // مرحله ۵: ساخت نقش Admin و تخصیص تمام Permissionها
        // ================================================================
        var adminRole = Role.Create("Admin", isSystemRole: true);
        adminRole.TenantId = tenant.Id;
        dbContext.Roles.Add(adminRole);

        var allPermissions = await dbContext.Permissions
            .ToListAsync(cancellationToken);

        // ⚠️ نکته‌ی مهم: اگر هیچ Permissionی در سیستم Seed نشده باشد،
        // Admin بدون Permission ساخته می‌شود که یک مشکل جدی است. در این
        // حالت باید یک هشدار لاگ شود تا تیم فنی از مشکل مطلع شود.
        if (allPermissions.Count == 0)
        {
            RegisterTenantLogs.NoPermissionsSeeded(logger, tenant.Id);
        }

        foreach (var permission in allPermissions)
        {
            var rolePermission = RolePermission.Create(adminRole.Id, permission.Id);
            dbContext.RolePermissions.Add(rolePermission);
        }

        // ================================================================
        // مرحله ۶: ساخت اولین کاربر (Admin) با رمز عبور هش‌شده
        // ================================================================
        string passwordHash;

        try
        {
            passwordHash = passwordHasher.Hash(request.AdminPassword);
        }
        catch (Exception hashEx)
        {
            RegisterTenantLogs.PasswordHashFailed(logger, hashEx, request.AdminUsername);

            return Result<RegisterTenantResponse>.Failure(
                "خطا در پردازش رمز عبور. لطفاً دوباره تلاش کنید.");
        }

        var adminUser = User.Create(
            username: request.AdminUsername,
            passwordHash: passwordHash,
            firstName: request.AdminFirstName,
            lastName: request.AdminLastName);

        adminUser.TenantId = tenant.Id;

        // ================================================================
        // مرحله ۷: اعطای دسترسی کامل به انبارها (رفع Gap جانبی)
        // ================================================================
        // ⚠️ چرا این خط اضافه شد (رفع یک Gap جانبی کشف‌شده در این گفتگو):
        // بدون این، مدیر تازه‌ساخته‌شده‌ی هر شرکت هیچ دسترسی‌ای به هیچ
        // انباری نداشت (چون HasAccessToAllWarehouses پیش‌فرضش false است) —
        // این خط تضمین می‌کند اولین Admin همیشه دسترسی کامل دارد.
        // ================================================================
        adminUser.GrantAccessToAllWarehouses();

        dbContext.Users.Add(adminUser);

        // ================================================================
        // مرحله ۸: اتصال کاربر Admin به نقش Admin
        // ================================================================
        var userRole = UserRole.Create(adminUser.Id, adminRole.Id);
        dbContext.UserRoles.Add(userRole);

        // ================================================================
        // مرحله ۹: صدور توکن‌ها (AccessToken و RefreshToken)
        // ================================================================
        // ⚠️ چرا این بخش قبل از SaveChangesAsync انجام می‌شود:
        // adminUser.Id و tenant.Id از قبل (طبق Create()) در دسترس‌اند؛
        // تولید Token هیچ وابستگی به این ندارد که رکورد واقعاً در دیتابیس
        // درج شده باشد.
        // ================================================================
        string accessToken;
        string refreshTokenPlainText;

        try
        {
            var adminPermissionCodes = allPermissions.Select(p => p.Code).ToList();
            accessToken = tokenService.GenerateAccessToken(
                adminUser.Id,
                tenant.Id,
                adminPermissionCodes);

            refreshTokenPlainText = tokenService.GenerateRefreshTokenPlainText();
            var refreshTokenHash = tokenService.HashRefreshToken(refreshTokenPlainText);

            var refreshToken = RefreshToken.Create(
                adminUser.Id,
                refreshTokenHash,
                DateTime.UtcNow.AddDays(7));

            dbContext.RefreshTokens.Add(refreshToken);
        }
        catch (Exception tokenEx)
        {
            RegisterTenantLogs.TokenGenerationFailed(logger, tokenEx, adminUser.Id);

            return Result<RegisterTenantResponse>.Failure(
                "خطا در تولید توکن دسترسی. لطفاً دوباره تلاش کنید.");
        }

        // ================================================================
        // مرحله ۱۰: ذخیره‌سازی اتمیک در دیتابیس
        // ================================================================
        // ⚠️ چرا یک SaveChangesAsync واحد:
        // تمام Entityهای بالا (Tenant، Licensing، Role/RolePermission،
        // User/UserRole، RefreshToken) با هم، در یک تراکنش واحد، ذخیره
        // می‌شوند.
        // ================================================================
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException dbEx)
        {
            // ================================================================
            // رفع Race Condition (همان الگوی CreateProductHandler)
            // ================================================================
            // ⚠️ این دقیقاً پنجره‌ی نادر هم‌زمانی است که چک AnyAsync بالا
            // نتوانست بگیرد. Unique Constraint دیتابیس (روی Tenants.Subdomain)
            // این تلاش دوم را رد کرده — این Handler آن Exception خام را می‌گیرد
            // و به همان پیام تمیز Business تبدیل می‌کند.
            // ================================================================
            RegisterTenantLogs.RaceConditionOnSubdomain(logger, dbEx, request.Subdomain);

            return Result<RegisterTenantResponse>.Failure("این زیردامنه قبلاً استفاده شده است.");
        }

        // ================================================================
        // مرحله ۱۱: لاگ موفقیت و بازگرداندن پاسخ
        // ================================================================
        RegisterTenantLogs.RegistrationSucceeded(
            logger,
            tenant.Id,
            adminUser.Id,
            normalizedSubdomain);

        return Result<RegisterTenantResponse>.Success(
            new RegisterTenantResponse(
                tenant.Id,
                adminUser.Id,
                accessToken,
                refreshTokenPlainText));
    }
}