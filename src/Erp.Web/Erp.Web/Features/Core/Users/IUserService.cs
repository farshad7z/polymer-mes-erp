using Erp.Shared.Contracts.Users;
using Erp.Web.Common;

namespace Erp.Web.Features.Core.Users;

/// <remarks>
/// چرا این سرویس هم به RoleListItemResponse نیاز دارد (وابستگی بین دو
/// Feature): صفحه‌ی مدیریت کاربران برای تخصیص نقش، باید لیست نقش‌های
/// موجود را هم بداند — این یک وابستگی طبیعی و منطقی بین دو Feature مرتبط
/// است (Users به Roles وابسته است)، نه یک اشتباه معماری؛ جهت وابستگی هم
/// منطقی است (Users می‌داند Roles چیست، نه برعکس).
/// </remarks>
public interface IUserService
{
    Task<ApiResult<List<UserListItemResponse>>> GetUsersAsync(CancellationToken cancellationToken = default);
    Task<ApiResult<CreateUserResponse>> CreateUserAsync(CreateUserRequest request, CancellationToken cancellationToken = default);
    Task<ApiResult> AssignRoleAsync(Guid userId, Guid roleId, CancellationToken cancellationToken = default);
    Task<ApiResult> DeactivateUserAsync(Guid userId, CancellationToken cancellationToken = default);
}