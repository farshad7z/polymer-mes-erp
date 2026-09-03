using Erp.Shared.Contracts.Common;
using Erp.Shared.Contracts.Roles;
using Erp.Web.Common;
using Erp.Web.Services;
using System.Net.Http.Json;

namespace Erp.Web.Features.Core.Roles;

public sealed class RoleService(ErpApiClient apiClient) : IRoleService
{
    private const string BaseRoute = "/api/v1/roles";

    public async Task<ApiResult<List<RoleListItemResponse>>> GetRolesAsync(CancellationToken cancellationToken = default)
    {
        var response = await apiClient.GetAsync(BaseRoute);
        return await ParseResponseAsync<List<RoleListItemResponse>>(response);
    }

    public async Task<ApiResult<CreateRoleResponse>> CreateRoleAsync(string name, CancellationToken cancellationToken = default)
    {
        var response = await apiClient.PostAsync(BaseRoute, new CreateRoleRequest(name));
        return await ParseResponseAsync<CreateRoleResponse>(response);
    }

    public async Task<ApiResult<List<PermissionModuleGroupResponse>>> GetAllPermissionsAsync(CancellationToken cancellationToken = default)
    {
        var response = await apiClient.GetAsync($"{BaseRoute}/permissions");
        return await ParseResponseAsync<List<PermissionModuleGroupResponse>>(response);
    }

    public async Task<ApiResult<RolePermissionIdsResponse>> GetRolePermissionsAsync(Guid roleId, CancellationToken cancellationToken = default)
    {
        var response = await apiClient.GetAsync($"{BaseRoute}/{roleId}/permission-ids");
        return await ParseResponseAsync<RolePermissionIdsResponse>(response);
    }

    public async Task<ApiResult> UpdateRolePermissionsAsync(
        Guid roleId, List<Guid> permissionIds, uint expectedRowVersion, CancellationToken cancellationToken = default)
    {
        var response = await apiClient.PutAsync(
            $"{BaseRoute}/{roleId}/permissions",
            new UpdateRolePermissionsRequest(permissionIds, expectedRowVersion));

        if (response.IsSuccessStatusCode)
            return ApiResult.Success();

        var error = await TryReadErrorAsync(response);
        return ApiResult.Failure(error?.Message ?? "خطای نامشخص در ارتباط با سرور.");
    }

    private static async Task<ApiResult<T>> ParseResponseAsync<T>(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            var data = await response.Content.ReadFromJsonAsync<T>();
            return data is not null
                ? ApiResult<T>.Success(data)
                : ApiResult<T>.Failure("پاسخ سرور نامعتبر بود.");
        }

        var error = await TryReadErrorAsync(response);
        return ApiResult<T>.Failure(error?.Message ?? "خطای نامشخص در ارتباط با سرور.");
    }

    private static async Task<ErrorResponse?> TryReadErrorAsync(HttpResponseMessage response)
    {
        try { return await response.Content.ReadFromJsonAsync<ErrorResponse>(); }
        catch { return null; }
    }
}