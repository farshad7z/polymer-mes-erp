using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Core.Roles.GetRoleList;

/// <summary>درخواست فهرست تمام نقش‌های شرکت جاری — برای نمایش در صفحه‌ی مدیریت نقش‌ها.</summary>
public sealed record GetRoleListQuery : IRequest<Result<List<RoleListItemDto>>>;

/// <summary>
/// چرا PermissionCount اینجا محاسبه‌شده می‌آید (نه لیست کامل Permission ها):
/// این Query برای نمایش «فهرست خلاصه» طراحی شده (سناریوی رایج جدول لیست)؛
/// دیدن جزئیات کامل Permission های یک نقش خاص، مسئولیت یک Query جدا
/// (GetRolePermissionsQuery، فایل بعدی) است — طبق اصل CQRS که هر Query باید
/// دقیقاً داده‌ی لازم برای همان صفحه/همان لحظه را برگرداند، نه همیشه «همه‌چیز».
/// </summary>
public sealed record RoleListItemDto(Guid Id, string Name, bool IsSystemRole, int PermissionCount);