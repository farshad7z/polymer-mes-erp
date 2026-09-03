using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Core.Permissions.GetPermissionsGroupedByModule;

/// <summary>
/// درخواست فهرست تمام Permission های سیستم، گروه‌بندی‌شده بر اساس ماژول —
/// برای نمایش در فرم «مدیریت دسترسی‌های یک نقش».
/// </summary>
/// <remarks>
/// چرا این Query جدا از GetRoleListQuery است (CQRS در عمل): این Query به
/// هیچ Role خاصی وابسته نیست — لیست کامل Permission های *سیستم* (سراسری،
/// نه مختص یک شرکت) است. صفحه‌ی مدیریت نقش، این لیست ثابت را یک‌بار
/// می‌خواند و کنارش، وضعیت «کدام‌ها برای این نقش خاص فعال است» را (از یک
/// Query دیگر، GetRolePermissionsQuery) جداگانه می‌گیرد.
/// </remarks>
public sealed record GetPermissionsGroupedByModuleQuery
    : IRequest<Result<List<PermissionModuleGroupDto>>>;

public sealed record PermissionModuleGroupDto(string Module, List<PermissionItemDto> Permissions);
public sealed record PermissionItemDto(Guid Id, string Code, string Description);