using Erp.Shared.Contracts.Common;
using Erp.Shared.Contracts.Users;
using Erp.Web.Common;
using Erp.Web.Services;
using System.Net.Http.Json;

namespace Erp.Web.Features.Core.Users;

public sealed class UserService(ErpApiClient apiClient) : IUserService
{
    private const string BaseRoute = "/api/v1/users";

    public async Task<ApiResult<List<UserListItemResponse>>> GetUsersAsync(CancellationToken cancellationToken = default)
    {
        var response = await apiClient.GetAsync(BaseRoute);
        return await ParseResponseAsync<List<UserListItemResponse>>(response);
    }

    public async Task<ApiResult<CreateUserResponse>> CreateUserAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
    {
        var response = await apiClient.PostAsync(BaseRoute, request);
        return await ParseResponseAsync<CreateUserResponse>(response);
    }

    public async Task<ApiResult> AssignRoleAsync(Guid userId, Guid roleId, CancellationToken cancellationToken = default)
    {
        var response = await apiClient.PostAsync($"{BaseRoute}/{userId}/roles", new AssignRoleRequest(roleId));
        if (response.IsSuccessStatusCode) return ApiResult.Success();

        var error = await TryReadErrorAsync(response);
        return ApiResult.Failure(error?.Message ?? "خطا در افزودن نقش.");
    }

    public async Task<ApiResult> DeactivateUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var response = await apiClient.PostAsync<object?>($"{BaseRoute}/{userId}/deactivate", null);
        if (response.IsSuccessStatusCode) return ApiResult.Success();

        var error = await TryReadErrorAsync(response);
        return ApiResult.Failure(error?.Message ?? "خطا در غیرفعال‌سازی کاربر.");
    }

    private static async Task<ApiResult<T>> ParseResponseAsync<T>(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            var data = await response.Content.ReadFromJsonAsync<T>();
            return data is not null ? ApiResult<T>.Success(data) : ApiResult<T>.Failure("پاسخ سرور نامعتبر بود.");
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