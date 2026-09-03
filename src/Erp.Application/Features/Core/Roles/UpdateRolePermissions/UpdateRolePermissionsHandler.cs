using Erp.Application.Common.Exceptions;
using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Domain.Entities.Core;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Core.Roles.UpdateRolePermissions;

public sealed class UpdateRolePermissionsHandler(IApplicationDbContext dbContext)
    : IRequestHandler<UpdateRolePermissionsCommand, Result>
{
    public async Task<Result> Handle(UpdateRolePermissionsCommand request, CancellationToken cancellationToken)
    {
        var role = await dbContext.Roles
            .FirstOrDefaultAsync(r => r.Id == request.RoleId, cancellationToken);

        if (role is null)
            return Result.Failure("نقش مورد نظر یافت نشد.");

        if (role.IsSystemRole)
            return Result.Failure("دسترسی‌های نقش‌های سیستمی (مثل Admin) قابل تغییر نیستند.");

        
        // چرا مقدار OriginalValue صریح ست می‌شود (نه فقط تکیه بر رفتار
        // خودکار EF Core): کاربر A این RowVersion را زمانی گرفته که صفحه
        // را باز کرده (که ممکن است دقیقه‌ها قبل از الان باشد)، نه همین لحظه
        // که ما تازه Role را از دیتابیس خوانده‌ایم. بدون این خط، EF Core
        // فقط xmin لحظه‌ی همین Query را به‌عنوان OriginalValue در نظر
        // می‌گیرد که همیشه «تازه» است — یعنی چک Concurrency عملاً هیچ‌وقت
        // با شکست مواجه نمی‌شد، چون همیشه با خودش مقایسه می‌شد!
        dbContext.Entry(role).Property<uint>("xmin").OriginalValue = request.ExpectedRowVersion;

        var requestedPermissionIds = request.PermissionIds.ToHashSet();

        var currentRolePermissions = await dbContext.RolePermissions
            .Where(rp => rp.RoleId == request.RoleId)
            .ToListAsync(cancellationToken);

        var currentPermissionIds = currentRolePermissions.Select(rp => rp.PermissionId).ToHashSet();

        var permissionIdsToRemove = currentPermissionIds.Except(requestedPermissionIds);
        var permissionIdsToAdd = requestedPermissionIds.Except(currentPermissionIds);

        foreach (var rolePermission in currentRolePermissions.Where(rp => permissionIdsToRemove.Contains(rp.PermissionId)))
        {
            dbContext.RolePermissions.Remove(rolePermission);
        }

        foreach (var permissionId in permissionIdsToAdd)
        {
            dbContext.RolePermissions.Add(RolePermission.Create(request.RoleId, permissionId));
        }

        // چرا این خط لازم است: طبق کامنت کامل خود متد MarkPermissionsChanged،
        // بدون این فراخوانی، Role هرگز واقعاً UPDATE نمی‌شود و چک xmin بی‌اثر می‌ماند.
        role.MarkPermissionsChanged();

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // چرا این پیام این‌قدر واضح و راهنماست (نه فقط «خطا رخ داد»):
            // طبق سناریوی دقیق ChatGPT — کاربر باید بفهمد *چرا* ذخیره نشد
            // (شخص دیگری همزمان تغییر داده) و *چیکار کند* (صفحه را دوباره
            // بارگذاری کند تا آخرین تغییرات را ببیند، سپس دوباره ویرایش کند).
            return Result.Failure(
                "این نقش هم‌زمان توسط شخص دیگری تغییر کرده است. لطفاً صفحه را دوباره بارگذاری و تغییرات را مجدداً اعمال کنید.");
        }

        return Result.Success();
    }
}