using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Core.Roles.GetRolePermissionIds;

/// <summary>
/// درخواست فهرست شناسه‌ی Permission هایی که یک نقش مشخص در حال حاضر دارد
/// — برای پیش‌تیک‌زدن Checkbox های صحیح در فرم مدیریت دسترسی.
/// </summary>
public sealed record GetRolePermissionIdsQuery(Guid RoleId) : IRequest<Result<List<Guid>>>;