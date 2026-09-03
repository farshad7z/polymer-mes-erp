using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Core.Users.AssignRole;

/// <summary>
/// درخواست افزودن یک نقش اضافی به یک کاربر موجود (بدون حذف نقش‌های قبلی‌اش).
/// </summary>
/// <remarks>
/// سناریوی مرتبط (سند ۲، بخش ۵ — چرا یک کاربر چند نقش دارد): مثلاً کاربری
/// که از قبل نقش «انباردار» دارد، حالا مسئولیت اضافی «تایید مرخصی واحد
/// خودش» هم پیدا می‌کند — این Command همان نقش دوم را اضافه می‌کند، بدون
/// این‌که نقش انباردار او را لمس کند.
/// </remarks>
public sealed record AssignRoleCommand(Guid UserId, Guid RoleId) : IRequest<Result>;