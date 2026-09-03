using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Core.Auth.RefreshTokenCommand;

/// <summary>
/// پردازش‌کننده‌ی تمدید نشست از طریق Refresh Token.
/// </summary>
/// <remarks>
/// سناریوی امنیتی کامل (طبق سند ۲، بخش ۵): این Handler دقیقاً همان مکانیزم
/// «Rotation + تشخیص سرقت» را پیاده می‌کند که در طراحی Entity RefreshToken
/// (فیلد ReplacedByTokenId) توضیح داده شده بود:
///
/// ۱. مسیر عادی: کاربر با یک Refresh Token معتبر و هنوز باطل‌نشده مراجعه
///    می‌کند → این توکن Revoke می‌شود، یک توکن جدید صادر و جایگزینش می‌شود.
///
/// ۲. مسیر سرقت: اگر توکنی که *قبلاً* Revoke شده (یعنی طبق زنجیره باید مرده
///    باشد) دوباره استفاده شود، این یعنی یک نسخه‌ی قدیمی از توکن جایی
///    (احتمالاً نزد یک مهاجم که قبلاً آن را کپی کرده) نگه‌داری و حالا
///    استفاده شده — در این حالت، *تمام* Refresh Token های فعال این کاربر
///    باطل می‌شوند (نه فقط همین یکی)، تا اگر مهاجم هنوز دسترسی دارد، کاملاً
///    قطع شود؛ کاربر واقعی هم مجبور به لاگین مجدد می‌شود.
/// </remarks>
public sealed class RefreshTokenHandler(
    IApplicationDbContext dbContext,
    ITokenService tokenService
) : IRequestHandler<RefreshTokenCommand, Result<RefreshTokenResponse>>
{
    public async Task<Result<RefreshTokenResponse>> Handle(
        RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        var incomingTokenHash = tokenService.HashRefreshToken(request.RefreshTokenPlainText);

        // چرا IgnoreQueryFilters اینجا لازم است: در این لحظه هنوز کاربر
        // شناخته‌شده نیست (دقیقاً همان دلیل LoginHandler) — TenantId کاربر
        // هنوز مشخص نشده، پس فیلتر سراسری چندمستأجری نباید مانع پیدا شدن
        // این رکورد شود.
        var matchedToken = await dbContext.RefreshTokens
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.TokenHash == incomingTokenHash, cancellationToken);

        // چرا پیام خطا اینجا هم عمومی و مبهم است: طبق همان اصل امنیتی که
        // در LoginHandler توضیح داده شد — جلوگیری از افشای اطلاعات اضافی
        // به یک مهاجم احتمالی درباره اینکه دقیقاً چرا رد شد.
        if (matchedToken is null)
            return Result<RefreshTokenResponse>.Failure("نشست نامعتبر است. لطفاً دوباره وارد شوید.");

        if (matchedToken.ExpiresAt < DateTime.UtcNow)
            return Result<RefreshTokenResponse>.Failure("نشست منقضی شده است. لطفاً دوباره وارد شوید.");

        // ⚠️ نقطه‌ی حیاتی تشخیص سرقت — طبق سناریوی بالا
        if (matchedToken.IsRevoked)
        {
            var allActiveTokensOfUser = await dbContext.RefreshTokens
                .IgnoreQueryFilters()
                .Where(t => t.UserId == matchedToken.UserId && !t.IsRevoked)
                .ToListAsync(cancellationToken);

            foreach (var activeToken in allActiveTokensOfUser)
            {
                // چرا هیچ replacedByTokenId اینجا پاس داده نمی‌شود (null
                // می‌ماند): این باطل‌سازی یک Rotation عادی نیست، یک اقدام
                // امنیتی اضطراری است — نباید در زنجیره‌ی عادی Rotation ثبت
                // شود، تا در بررسی‌های بعدی این رویداد به‌وضوح از یک
                // Rotation معمولی قابل‌تشخیص بماند.
                activeToken.Revoke();
            }

            await dbContext.SaveChangesAsync(cancellationToken);

            // TODO (سند ۷، بخش ۶): اینجا دقیقاً همان‌جایی است که باید یک
            // SecurityEventLog با EventType=TokenReuseDetected ثبت شود —
            // این یک سیگنال امنیتی بسیار مهم است که باید در گزارش‌های
            // حسابرسی سند ۷ قابل‌مشاهده باشد.

            return Result<RefreshTokenResponse>.Failure(
                "فعالیت مشکوک تشخیص داده شد. تمام نشست‌های شما به‌دلایل امنیتی خاتمه یافتند؛ لطفاً دوباره وارد شوید.");
        }

        var user = await dbContext.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == matchedToken.UserId, cancellationToken);

        if (user is null || !user.IsActive)
            return Result<RefreshTokenResponse>.Failure("نشست نامعتبر است. لطفاً دوباره وارد شوید.");

        // ==========================================================
        // 👇 اصلاح حیاتی: دریافت Permissionهای کاربر قبل از ساخت توکن جدید
        // ==========================================================
        var userPermissionCodes = await dbContext.UserRoles
            .Where(ur => ur.UserId == user.Id)
            .Join(dbContext.RolePermissions, ur => ur.RoleId, rp => rp.RoleId, (ur, rp) => rp.PermissionId)
            .Join(dbContext.Permissions, permissionId => permissionId, p => p.Id, (permissionId, p) => p.Code)
            .Distinct()
            .ToListAsync(cancellationToken);

        // حالا توکن جدید را با لیست Permissionها می‌سازیم
        var newAccessToken = tokenService.GenerateAccessToken(user.Id, user.TenantId, userPermissionCodes);

        // --- مسیر عادی: Rotation ---
        var newRefreshTokenPlainText = tokenService.GenerateRefreshTokenPlainText();
        var newRefreshTokenHash = tokenService.HashRefreshToken(newRefreshTokenPlainText);

        var newRefreshToken = Domain.Entities.Core.RefreshToken.Create(
            user.Id, newRefreshTokenHash, DateTime.UtcNow.AddDays(7));
        dbContext.RefreshTokens.Add(newRefreshToken);

        // چرا SaveChangesAsync اول یک‌بار لازم است قبل از Revoke: تا
        // newRefreshToken.Id واقعاً توسط دیتابیس تولید و در دسترس باشد، پیش
        // از این‌که به‌عنوان ReplacedByTokenId به توکن قدیمی پاس داده شود.
        await dbContext.SaveChangesAsync(cancellationToken);

        matchedToken.Revoke(replacedByTokenId: newRefreshToken.Id);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result<RefreshTokenResponse>.Success(
            new RefreshTokenResponse(newAccessToken, newRefreshTokenPlainText));
    }
}