using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Core.Users.GetUserList;

/// <summary>
/// درخواست فهرست تمام کاربران شرکت جاری — برای نمایش در صفحه‌ی مدیریت کاربران.
/// </summary>
/// <remarks>
/// چرا این Query نام‌های نقش‌ها را هم برمی‌گرداند (نه فقط شناسه‌شان): طبق
/// اصل CQRS، یک Query باید دقیقاً داده‌ی آماده‌ی نمایش را برگرداند — اگر فقط
/// RoleId ها برمی‌گشت، خود Blazor مجبور بود یک درخواست جداگانه برای ترجمه‌ی
/// هر شناسه به نام قابل‌نمایش بزند؛ این کار این ترجمه را یک‌بار، سمت سرور،
/// با یک Join انجام می‌دهد.
/// </remarks>
public sealed record GetUserListQuery : IRequest<Result<List<UserListItemDto>>>;

public sealed record UserListItemDto(
    Guid Id,
    string Username,
    string FullName,
    string? Email,
    bool IsActive,
    DateTime? LastLoginAt,
    List<string> RoleNames);