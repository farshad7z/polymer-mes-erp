using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Core.Users.DeactivateUser;

/// <remarks>
/// سناریوی ۴ سند ۲ (غیرفعال‌سازی کاربر) — پیاده‌سازی کامل: طبق طراحی Entity
/// User، متد Deactivate() فقط IsActive را عوض می‌کند؛ مسئولیت Revoke کردن
/// تمام RefreshToken های فعال (تا کاربر فوراً از تمام Session ها خارج شود)
/// عمداً به این Handler سطح بالاتر واگذار شده — دقیقاً طبق دلیلی که در کامنت
/// خود متد User.Deactivate() نوشته شده بود.
/// </remarks>
public sealed class DeactivateUserHandler(IApplicationDbContext dbContext)
    : IRequestHandler<DeactivateUserCommand, Result>
{
    public async Task<Result> Handle(DeactivateUserCommand request, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);

        if (user is null)
            return Result.Failure("کاربر مورد نظر یافت نشد.");

        user.Deactivate();

        // چرا این‌جا تمام RefreshToken های فعال این کاربر Revoke می‌شوند
        // (طبق سناریوی ۴ سند ۲): بدون این کار، اگر کاربر همین الان لاگین
        // بوده، تا انقضای طبیعی Access Token فعلی‌اش (حداکثر ۳۰ دقیقه) و
        // Refresh Token هایش (تا ۷ روز)، همچنان می‌تواند به سیستم دسترسی
        // داشته باشد — که کاملاً برخلاف انتظار «غیرفعال‌سازی فوری» است.
        var activeTokens = await dbContext.RefreshTokens
            .Where(t => t.UserId == user.Id && !t.IsRevoked)
            .ToListAsync(cancellationToken);

        foreach (var token in activeTokens)
        {
            token.Revoke();
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}