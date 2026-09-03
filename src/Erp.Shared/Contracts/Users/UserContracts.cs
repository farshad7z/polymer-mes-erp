namespace Erp.Shared.Contracts.Users;

/// <remarks>
/// چرا این Contract ها اینجا (نه در Erp.Application): همان دلیل کامل
/// RoleContracts — مرز پایدار بین Api و Web.
/// </remarks>
public sealed record UserListItemResponse(
    Guid Id, string Username, string FullName, string? Email,
    bool IsActive, DateTime? LastLoginAt, List<string> RoleNames);

public sealed record CreateUserRequest(
    string Username, string Password, string FirstName, string LastName,
    string? Email, string? PersonnelCode, List<Guid> RoleIds);

public sealed record CreateUserResponse(Guid UserId, string Username);

public sealed record AssignRoleRequest(Guid RoleId);

public sealed record RoleOptionResponse(Guid Id, string Name);