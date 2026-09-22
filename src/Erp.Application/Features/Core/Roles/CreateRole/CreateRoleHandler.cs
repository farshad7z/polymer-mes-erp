using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Domain.Entities.Core;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Core.Roles.CreateRole;

/// <remarks>
/// چرا isSystemRole همیشه false است در این Handler (طبق سند ۲، بخش ۵):
/// نقش‌های سیستمی (مثل «Admin») فقط در لحظه‌ی RegisterTenantCommand، به‌صورت
/// خودکار و با isSystemRole=true ساخته می‌شوند — این Command عمومی که Admin
/// از پنل مدیریتی صدا می‌زند، هرگز نباید بتواند یک نقش «محافظت‌شده» جدید
/// بسازد؛ اگر بتواند، اصل محافظتی IsSystemRole (که جلوی حذف/دستکاری نقش
/// Admin را می‌گیرد) بی‌معنا می‌شد.
/// </remarks>
public sealed class CreateRoleHandler(IApplicationDbContext dbContext)
    : IRequestHandler<CreateRoleCommand, Result<CreateRoleResponse>>
{
    public async Task<Result<CreateRoleResponse>> Handle(
        CreateRoleCommand request, CancellationToken cancellationToken)
    {
        // چرا این چک لازم است (طبق UX_Roles_TenantId_Name که در
        // RoleConfiguration تعریف کردیم): پیام خطای فارسی و قابل‌فهم به‌جای
        // Exception خام دیتابیس. چون این Handler توسط یک کاربر لاگین‌شده
        // فراخوانی می‌شود، فیلتر چندمستأجری خودکار (Interceptor) دقیقاً
        // همان چیزی است که می‌خواهیم: فقط داخل همین شرکت چک شود.
        var nameTaken = await dbContext.Roles
            .AnyAsync(r => r.Name == request.Name, cancellationToken);

        if (nameTaken)
            return Result<CreateRoleResponse>.Failure("نقشی با این نام قبلاً در شرکت شما ثبت شده است.");

        var role = Role.Create(request.Name, isSystemRole: false);
        dbContext.Roles.Add(role);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // همان الگوی CreateProduct: AnyAsync alone در برابر race کافی نیست.
            return Result<CreateRoleResponse>.Failure(
                "نقشی با این نام قبلاً در شرکت شما ثبت شده است.");
        }

        return Result<CreateRoleResponse>.Success(new CreateRoleResponse(role.Id, role.Name));
    }
}