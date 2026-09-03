using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Domain.Entities.Core;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Core.Tenants.RegisterTenant;

/// <summary>
/// پردازش‌کننده‌ی ثبت‌نام شرکت جدید.
/// </summary>
/// <remarks>
/// چرا این Handler این‌همه چیز با هم می‌سازد (طبق سند ۲ سناریو ۱، تکمیل‌شده
/// با سند ۱۴): تا هرگز یک شرکت «نیمه‌ساخته» باقی نماند — چون همه‌ی این
/// Entity ها تنها در یک فراخوانی SaveChangesAsync ذخیره می‌شوند، EF Core
/// این کار را در یک تراکنش دیتابیسی اتمی انجام می‌دهد: یا همه با هم ذخیره
/// می‌شوند، یا (در صورت خطا) هیچ‌کدام.
///
/// چرا این Handler به IApplicationDbContext وابسته است، نه مستقیم به
/// ErpDbContext: طبق قانون رفرنس سند ۱ (بخش ۳)، Erp.Application هرگز نباید
/// به Erp.Infrastructure رفرنس داشته باشد؛ IApplicationDbContext همان
/// Interface واسطی است که این قانون را بدون نیاز به یک لایه Repository
/// اضافه، رعایت می‌کند.
/// </remarks>
public sealed class RegisterTenantHandler(
    IApplicationDbContext dbContext,
    IPasswordHasher passwordHasher,
    ITokenService tokenService
) : IRequestHandler<RegisterTenantCommand, Result<RegisterTenantResponse>>
{
    public async Task<Result<RegisterTenantResponse>> Handle(
        RegisterTenantCommand request, CancellationToken cancellationToken)
    {
        var subdomainTaken = await dbContext.Tenants
            .AnyAsync(t => t.Subdomain == request.Subdomain.ToLowerInvariant(), cancellationToken);

        if (subdomainTaken)
            return Result<RegisterTenantResponse>.Failure("این زیردامنه قبلاً استفاده شده است.");

        // --- گام ۱: ساخت Tenant (سند ۲) ---
        var tenant = Tenant.Create(request.CompanyName, request.Subdomain, request.DefaultCurrencyCode);
        dbContext.Tenants.Add(tenant);

        // --- گام ۲: ساخت زیرساخت لایسنسینگ (سند ۱۴) ---
        var licenseInstallation = LicenseInstallation.Create(tenant.Id);
        dbContext.LicenseInstallations.Add(licenseInstallation);

        var clockAnchor = LicenseClockAnchor.CreateInitial(tenant.Id);
        dbContext.LicenseClockAnchors.Add(clockAnchor);

        // --- گام ۳: ساخت نقش پیش‌فرض «Admin» (سند ۲) ---
        var adminRole = Role.Create("Admin", isSystemRole: true);
        adminRole.TenantId = tenant.Id;
        dbContext.Roles.Add(adminRole);

        var allPermissions = await dbContext.Permissions.ToListAsync(cancellationToken);
        foreach (var permission in allPermissions)
        {
            var rolePermission = RolePermission.Create(adminRole.Id, permission.Id);
            dbContext.RolePermissions.Add(rolePermission);
        }

        // --- گام ۴: ساخت اولین کاربر (Admin) ---
        var passwordHash = passwordHasher.Hash(request.AdminPassword);
        var adminUser = User.Create(
            username: request.AdminUsername,
            passwordHash: passwordHash,
            firstName: request.AdminFirstName,
            lastName: request.AdminLastName);
        adminUser.TenantId = tenant.Id;
        dbContext.Users.Add(adminUser);

        var userRole = UserRole.Create(adminUser.Id, adminRole.Id);
        dbContext.UserRoles.Add(userRole);

        await dbContext.SaveChangesAsync(cancellationToken);

        // --- گام ۵: صدور توکن ورود، تا کاربر بلافاصله لاگین بماند ---
        var adminPermissionCodes = allPermissions.Select(p => p.Code).ToList();
        var accessToken = tokenService.GenerateAccessToken(adminUser.Id, tenant.Id, adminPermissionCodes);
        var refreshTokenPlainText = tokenService.GenerateRefreshTokenPlainText();
        var refreshTokenHash = tokenService.HashRefreshToken(refreshTokenPlainText);

        var refreshToken = RefreshToken.Create(
            adminUser.Id, refreshTokenHash, DateTime.UtcNow.AddDays(7));
        dbContext.RefreshTokens.Add(refreshToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result<RegisterTenantResponse>.Success(
            new RegisterTenantResponse(tenant.Id, adminUser.Id, accessToken, refreshTokenPlainText));
    }
}