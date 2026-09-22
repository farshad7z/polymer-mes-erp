using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Domain.Entities.Core;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Core.Users.AssignRole;

public sealed class AssignRoleHandler(IApplicationDbContext dbContext)
    : IRequestHandler<AssignRoleCommand, Result>
{
    public async Task<Result> Handle(AssignRoleCommand request, CancellationToken cancellationToken)
    {
        // چرا وجود واقعی User و Role هر دو باید صریح چک شوند: طبق سند ۲
        // (بخش ۵)، UserRole یک جدول واسط بدون FK واقعی تعریف‌شده مستقیم
        // روی Guid ساده است در سطح Domain (به‌همان دلیل که در بخش کامنت‌های
        // UserConfiguration درباره‌ی «رفرنس نرم» توضیح دادیم برای EmployeeId)
        // — پس این اعتبارسنجی باید در سطح Handler انجام شود، دیتابیس خودش
        // به‌تنهایی جلوی یک RoleId ناموجود را نمی‌گیرد مگر FK واقعی تعریف
        // کرده باشیم (که در RolePermissionConfiguration کردیم، ولی همین‌جا
        // برای اطمینان مضاعف و پیام خطای بهتر هم چک می‌کنیم).
        var userExists = await dbContext.Users.AnyAsync(u => u.Id == request.UserId, cancellationToken);
        if (!userExists)
            return Result.Failure("کاربر مورد نظر یافت نشد.");

        var roleExists = await dbContext.Roles.AnyAsync(r => r.Id == request.RoleId, cancellationToken);
        if (!roleExists)
            return Result.Failure("نقش مورد نظر یافت نشد.");

        // چرا این چک تکراری‌بودن لازم است: طبق UX_UserRoles_UserId_RoleId
        // (که در UserRoleConfiguration تعریف کردیم)، تلاش برای افزودن یک
        // ترکیب تکراری، یک Exception خام از دیتابیس پرتاب می‌کند — این چک
        // پیشاپیش، یک پیام خطای فارسی و قابل‌فهم به‌جایش برمی‌گرداند.
        var alreadyAssigned = await dbContext.UserRoles
            .AnyAsync(ur => ur.UserId == request.UserId && ur.RoleId == request.RoleId, cancellationToken);

        if (alreadyAssigned)
            return Result.Failure("این نقش قبلاً به این کاربر تخصیص داده شده است.");

        var userRole = UserRole.Create(request.UserId, request.RoleId);
        dbContext.UserRoles.Add(userRole);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Result.Failure(
                "این نقش قبلاً به این کاربر تخصیص داده شده است.");
        }

        return Result.Success();
    }
}