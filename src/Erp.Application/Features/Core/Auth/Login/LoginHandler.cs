using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Domain.Entities.Core;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Core.Auth.Login;

/// <remarks>
/// تفاوت با نسخه قبلی: جست‌وجوی Tenant حالا مستقیم بر اساس Id (که از صفحه‌ی
/// انتخاب شرکت آمده) است، نه Subdomain تایپی — بقیه‌ی منطق امنیتی (پیام
/// خطای مبهم یکسان برای «شرکت نیست»/«رمز اشتباه»، طبق اصل جلوگیری از User
/// Enumeration که در نسخه قبلی این Handler توضیح داده شد) دقیقاً حفظ شده است.
///
/// چرا IgnoreQueryFilters اینجا هنوز لازم است (با اینکه TenantId مستقیم
/// داریم): چون کاربر در این لحظه هنوز JWT معتبر ندارد، JwtTenantProvider
/// (نسخه‌ی واقعی جدید) هم Guid.Empty برمی‌گرداند — دقیقاً همان دلیل قبلی،
/// فقط حالا با یک TenantProvider واقعی به‌جای Temporary.
/// </remarks>
public sealed class LoginHandler(
    IApplicationDbContext dbContext,
    IPasswordHasher passwordHasher,
    ITokenService tokenService
) : IRequestHandler<LoginCommand, Result<LoginResponse>>
{
    public async Task<Result<LoginResponse>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken);

        if (tenant is null)
            return Result<LoginResponse>.Failure("نام کاربری یا رمز عبور اشتباه است.");

        if (!tenant.IsActive)
            return Result<LoginResponse>.Failure("حساب این شرکت غیرفعال است.");

        // ⚠️ نقطه‌ی امنیتی حیاتی (پاسخ مستقیم به دغدغه‌ی «فیلتر کاربران بر
        // اساس شرکت» تو سوالت): این شرط u.TenantId == tenant.Id دقیقاً
        // همان تضمینی است که می‌خواستی — یک کاربر با همین Username ممکن
        // است در ۵ شرکت مختلف روی این پلتفرم وجود داشته باشد (چون یکتایی
        // Username فقط در سطح Tenant است، طبق UX_Users_TenantId_Username)؛
        // این شرط تضمین می‌کند فقط دقیقاً همان رکورد متعلق به شرکت
        // انتخاب‌شده بررسی شود، نه یک کاربر هم‌نام در شرکت دیگر.
        var user = await dbContext.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                u => u.TenantId == tenant.Id && u.Username == request.Username.ToLowerInvariant(),
                cancellationToken);

        if (user is null || !user.IsActive)
            return Result<LoginResponse>.Failure("نام کاربری یا رمز عبور اشتباه است.");

        if (!passwordHasher.Verify(request.Password, user.PasswordHash))
            return Result<LoginResponse>.Failure("نام کاربری یا رمز عبور اشتباه است.");

        user.RecordLogin();

        var userPermissionCodes = await dbContext.UserRoles
            .Where(ur => ur.UserId == user.Id)
            .Join(dbContext.RolePermissions, ur => ur.RoleId, rp => rp.RoleId, (ur, rp) => rp.PermissionId)
            .Join(dbContext.Permissions, permissionId => permissionId, p => p.Id, (permissionId, p) => p.Code)
            .Distinct()
            .ToListAsync(cancellationToken);

        var accessToken = tokenService.GenerateAccessToken(user.Id, tenant.Id, userPermissionCodes);
        var refreshTokenPlainText = tokenService.GenerateRefreshTokenPlainText();
        var refreshTokenHash = tokenService.HashRefreshToken(refreshTokenPlainText);

        var refreshToken = RefreshToken.Create(user.Id, refreshTokenHash, DateTime.UtcNow.AddDays(7));
        dbContext.RefreshTokens.Add(refreshToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result<LoginResponse>.Success(new LoginResponse(accessToken, refreshTokenPlainText));
    }
}