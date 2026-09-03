using Erp.Shared.Contracts.Common;
using Erp.Shared.Contracts.Licensing;
using Erp.Web.Common;
using Erp.Web.Services;
using System.Net.Http.Json;

namespace Erp.Web.Features.Core.Licensing;

/// <remarks>
/// چرا این کلاس دقیقاً همان ساختار سه‌بخشی RoleService/UserService را
/// تکرار می‌کند (Route ثابت + متدهای نازک + ParseResponseAsync مشترک):
/// این تکرار عمدی و آگاهانه است، نه کپی‌کاری بی‌دقت — طبق تصمیم این گفتگو
/// (بخش «چرا این کلاس Business Logic ندارد»)، هر Feature Service باید
/// کاملاً مستقل و قابل تغییر جداگانه بماند؛ استخراج یک BaseApiService
/// انتزاعی مشترک، دقیقاً همان Overengineering ای است که در سند اصلی
/// (پاسخ به ChatGPT) قول دادیم ازش پرهیز کنیم — سه-چهار متد کوتاه، ارزش
/// یک لایه‌ی انتزاعی اضافه را ندارد.
/// </remarks>
public sealed class LicensingService(ErpApiClient apiClient) : ILicensingService
{
    private const string BaseRoute = "/api/v1/licensing";

    public async Task<ApiResult<InstallationInfoResponse>> GetInstallationInfoAsync(CancellationToken cancellationToken = default)
    {
        var response = await apiClient.GetAsync($"{BaseRoute}/installation");
        return await ParseResponseAsync<InstallationInfoResponse>(response);
    }

    public async Task<ApiResult<ApplyLicenseResponse>> ApplyLicenseAsync(string licenseToken, CancellationToken cancellationToken = default)
    {
        var response = await apiClient.PostAsync($"{BaseRoute}/apply", new ApplyLicenseRequest(licenseToken));
        return await ParseResponseAsync<ApplyLicenseResponse>(response);
    }

    public async Task<ApiResult<List<LicenseHistoryItemResponse>>> GetLicenseHistoryAsync(CancellationToken cancellationToken = default)
    {
        var response = await apiClient.GetAsync($"{BaseRoute}/history");
        return await ParseResponseAsync<List<LicenseHistoryItemResponse>>(response);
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