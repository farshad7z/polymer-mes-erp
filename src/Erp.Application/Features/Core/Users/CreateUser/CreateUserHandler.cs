using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Domain.Entities.Core;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Core.Users.CreateUser;

/// <remarks>
/// چرا این Handler وابسته به IApplicationDbContext است (نه ErpDbContext):
/// طبق قانون رفرنس سند ۱ (بخش ۳)، تکرار همان الگوی معماری که در
/// RegisterTenantHandler/LoginHandler هم رعایت شد.
/// </remarks>
public sealed class CreateUserHandler(
    IApplicationDbContext dbContext,
    IPasswordHasher passwordHasher
) : IRequestHandler<CreateUserCommand, Result<CreateUserResponse>>
{
    public async Task<Result<CreateUserResponse>> Handle(
        CreateUserCommand request, CancellationToken cancellationToken)
    {
        // چرا این چک لازم است (طبق UX_Users_TenantId_Username که در
        // UserConfiguration تعریف کردیم): پیام خطای فارسی و قابل‌فهم به‌جای
        // Exception خام دیتابیس هنگام نقض Unique Constraint.
        //
        // نکته: چون این Handler توسط یک کاربر لاگین‌شده (Admin) فراخوانی
        // می‌شود، برخلاف RegisterTenant/Login، اینجا نیازی به
        // IgnoreQueryFilters نیست — فیلتر خودکار چندمستأجری (که از JWT
        // Admin جاری TenantId درست را می‌خواند) دقیقاً همان چیزی است که
        // می‌خواهیم: فقط داخل همین شرکت، یکتایی Username چک شود.
        var usernameTaken = await dbContext.Users
            .AnyAsync(u => u.Username == request.Username.ToLowerInvariant(), cancellationToken);

        if (usernameTaken)
            return Result<CreateUserResponse>.Failure("این نام کاربری قبلاً استفاده شده است.");

        // =================================================================
        // 👇 ۲. بررسی سقف مجاز کاربران بر اساس لایسنس (بلوک جدید)
        // =================================================================
        // چرا این چک اینجا و نه در یک Behavior سراسری جدا (مثل LicenseEnforcementBehavior):
        // LicenseEnforcementBehavior فقط چک می‌کند «آیا این نوع عملیات اصلاً در این
        // پلن مجاز است» (طبق [RequiresPlan])؛ این‌جا یک چک متفاوت و مقداری
        // (Quantitative) است — «چند تا از این منبع مجاز است»، که نیاز به شمارش
        // واقعی رکوردهای موجود دارد و طبیعتاً باید داخل خود Handler مربوطه باشد،
        // نه یک قانون عمومی و بدون‌context در سطح Pipeline.
        var currentUserCount = await dbContext.Users.CountAsync(cancellationToken);

        var latestAppliedGrant = await dbContext.LicenseGrants
            .Where(g => g.Status == Erp.Domain.Entities.Core.LicenseGrantStatus.Applied)
            .OrderByDescending(g => g.AppliedAt)
            .FirstOrDefaultAsync(cancellationToken);

        // چرا اگر هیچ LicenseGrant ای وجود نداشت (شرکت هنوز هیچ لایسنسی اعمال
        // نکرده، یعنی هنوز در پلن پیش‌فرض Free است)، یک محدودیت پیش‌فرض سخت‌گیرانه
        // اعمال می‌شود: طبق سوال کاربر («اگه لایسنس نداشت یا Free بود ۵ تا کاربر
        // مجاز باشند») — این عدد باید از یک‌جای مرکزی خوانده شود، نه Hardcode
        // پراکنده در هر Handler؛ به همین دلیل از یک ثابت مشترک (پایین همین بخش)
        // استفاده می‌شود.
        var maxAllowedUsers = latestAppliedGrant?.ValidatedMaxUsers
            ?? Erp.Domain.Constants.LicenseDefaults.FreeMaxUsers;

        if (currentUserCount >= maxAllowedUsers)
        {
            return Result<CreateUserResponse>.Failure(
                $"سقف مجاز تعداد کاربران ({maxAllowedUsers} نفر) طبق پلن اشتراک فعلی شما پر شده است. " +
                "برای افزایش این سقف، لایسنس جدیدی اعمال کنید.");
        }
        // =================================================================


        // چرا نقش‌های درخواستی باید از قبل در دیتابیس (و متعلق به همین
        // Tenant) وجود داشته باشند: تا کاربر Admin نتواند یک RoleId جعلی یا
        // متعلق به شرکت دیگری را (با دستکاری مستقیم درخواست) به یک کاربر
        // تخصیص دهد — فیلتر چندمستأجری خودکار روی dbContext.Roles هم اینجا
        // این محافظت را به‌طور طبیعی فراهم می‌کند.
        var validRoles = await dbContext.Roles
            .Where(r => request.RoleIds.Contains(r.Id))
            .ToListAsync(cancellationToken);

        if (validRoles.Count != request.RoleIds.Count)
            return Result<CreateUserResponse>.Failure("یک یا چند نقش انتخاب‌شده معتبر نیست.");

        var passwordHash = passwordHasher.Hash(request.Password);
        var user = User.Create(
            username: request.Username,
            passwordHash: passwordHash,
            firstName: request.FirstName,
            lastName: request.LastName,
            email: request.Email,
            personnelCode: request.PersonnelCode);

        // چرا TenantId اینجا دستی ست نمی‌شود (برخلاف RegisterTenantHandler):
        // این‌جا AuditableEntitySaveChangesInterceptor که ساختیم، خودکار این
        // کار را انجام می‌دهد — چون این Handler توسط یک کاربر لاگین‌شده (با
        // TenantId مشخص در JWT) فراخوانی می‌شود، نه در لحظه‌ی ساخت اولین
        // Tenant که هنوز هیچ کاربر لاگین‌شده‌ای وجود نداشت.
        dbContext.Users.Add(user);

        // چرا SaveChanges اول لازم است (قبل از ساخت UserRole ها): تا
        // user.Id واقعاً توسط دیتابیس/Interceptor تثبیت شده باشد، پیش از
        // این‌که به‌عنوان Foreign Key در جدول واسط استفاده شود.
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Result<CreateUserResponse>.Failure(
                "این نام کاربری قبلاً استفاده شده است.");
        }

        foreach (var roleId in request.RoleIds)
        {
            var userRole = UserRole.Create(user.Id, roleId);
            dbContext.UserRoles.Add(userRole);
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Result<CreateUserResponse>.Failure(
                "این نام کاربری قبلاً استفاده شده است.");
        }

        return Result<CreateUserResponse>.Success(new CreateUserResponse(user.Id, user.Username));
    }
}