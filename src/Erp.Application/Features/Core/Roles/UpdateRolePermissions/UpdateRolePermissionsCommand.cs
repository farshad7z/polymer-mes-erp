using Erp.Application.Common.Behaviors;
using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Core.Roles.UpdateRolePermissions;

/// <summary>
/// جایگزینی کامل مجموعه‌ی Permission های یک نقش با مجموعه‌ی جدید (Sync، نه Toggle تکی).
/// </summary>
/// <remarks>
/// چرا این Command کل لیست را یک‌جا Sync می‌کند (نه یک Command
/// جدا AddPermissionToRole/RemovePermissionFromRole برای هر تیک‌زدن):
/// در فرم مدیریت دسترسی، کاربر معمولاً چند Checkbox را با هم تغییر می‌دهد و
/// یک دکمه‌ی «ذخیره» واحد می‌زند — طراحی یک Command واحد که کل مجموعه‌ی
/// نهایی را می‌گیرد، هم از نظر تعداد درخواست HTTP (یک درخواست به‌جای N
/// درخواست جدا برای هر تیک) کارآمدتر است، هم از نظر Atomicity ساده‌تر
/// (نیازی به هماهنگی چند Request جدا برای رسیدن به یک حالت نهایی نیست).
///
/// چرا ITransactionalRequest: این عملیات ممکن است هم‌زمان چند
/// RolePermission را حذف و چند مورد جدید اضافه کند — طبق همان درس
/// TransactionBehavior که در CreateUserCommand یاد گرفتیم، باید Atomic باشد.
/// </remarks>
public sealed record UpdateRolePermissionsCommand(Guid RoleId, List<Guid> PermissionIds, uint ExpectedRowVersion)
    : IRequest<Result>, ITransactionalRequest;