using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Core.Users.GetUserList;

public sealed class GetUserListHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetUserListQuery, Result<List<UserListItemDto>>>
{
    public async Task<Result<List<UserListItemDto>>> Handle(
        GetUserListQuery request, CancellationToken cancellationToken)
    {
        // چرا کاربران (بدون فیلتر IsActive) همه با هم برگردانده می‌شوند، نه
        // فقط کاربران فعال: طبق سند ۲ (بخش ۵ — چرا Deactivate به‌جای Delete)،
        // کاربران غیرفعال باید همچنان در این لیست دیده شوند (با یک نشانه‌ی
        // بصری «غیرفعال») تا Admin بتواند تاریخچه‌ی کامل پرسنل شرکت را ببیند
        // و در صورت نیاز، دوباره فعالشان کند — پنهان‌کردن کامل آن‌ها از لیست
        // برخلاف همان فلسفه‌ی «هیچ داده‌ای گم نمی‌شود» است.
        var users = await dbContext.Users
            .OrderBy(u => u.FirstName)
            .Select(u => new UserListItemDto(
                u.Id,
                u.Username,
                u.FirstName + " " + u.LastName,
                u.Email,
                u.IsActive,
                u.LastLoginAt,
                // چرا این ساب‌کوئری Join سه‌مرحله‌ای اینجا مستقیم نوشته
                // می‌شود (نه یک متد جدا): طبق تصمیم سند ۲ (Handler ها
                // مستقیم با DbContext کار می‌کنند)، EF Core این را به یک
                // SQL بهینه (با Join واقعی، نه N+1 Query جدا برای هر
                // کاربر) ترجمه می‌کند — چون کل عبارت داخل یک Select واحد است.
                dbContext.UserRoles
                    .Where(ur => ur.UserId == u.Id)
                    .Join(dbContext.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name)
                    .ToList()))
            .ToListAsync(cancellationToken);

        return Result<List<UserListItemDto>>.Success(users);
    }
}