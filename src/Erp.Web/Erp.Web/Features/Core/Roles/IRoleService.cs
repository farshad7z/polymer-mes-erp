using Erp.Shared.Contracts.Roles;
using Erp.Web.Common;

namespace Erp.Web.Features.Core.Roles;

public interface IRoleService
{
    Task<ApiResult<List<RoleListItemResponse>>> GetRolesAsync(CancellationToken cancellationToken = default);
    Task<ApiResult<CreateRoleResponse>> CreateRoleAsync(string name, CancellationToken cancellationToken = default);
    Task<ApiResult<List<PermissionModuleGroupResponse>>> GetAllPermissionsAsync(CancellationToken cancellationToken = default);
    Task<ApiResult<RolePermissionIdsResponse>> GetRolePermissionsAsync(Guid roleId, CancellationToken cancellationToken = default);
    Task<ApiResult> UpdateRolePermissionsAsync(Guid roleId, List<Guid> permissionIds, uint expectedRowVersion, CancellationToken cancellationToken = default);
}