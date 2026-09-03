using Erp.Shared.Contracts.Licensing;
using Erp.Web.Common;

namespace Erp.Web.Features.Core.Licensing;

/// <summary>
/// مسئول تمام ارتباطات HTTP مربوط به ماژول لایسنسینگ — طبق همان الگوی
/// IRoleService/IUserService که در این گفتگو برای یکپارچگی معماری تثبیت شد.
/// </summary>
/// <remarks>
/// چرا این سه متد به هیچ Feature دیگری وابسته نیستند (برخلاف IUserService
/// که به RoleOptionResponse از Roles وابسته بود): ماژول لایسنسینگ طبق سند
/// ۱۴ کاملاً مستقل است — Installation/Grant/ClockAnchor فقط به خود Tenant
/// وابسته‌اند، نه به Users یا Roles؛ این استقلال در سطح Contract هم به‌طور
/// طبیعی منعکس شده.
/// </remarks>
public interface ILicensingService
{
    Task<ApiResult<InstallationInfoResponse>> GetInstallationInfoAsync(CancellationToken cancellationToken = default);
    Task<ApiResult<ApplyLicenseResponse>> ApplyLicenseAsync(string licenseToken, CancellationToken cancellationToken = default);
    Task<ApiResult<List<LicenseHistoryItemResponse>>> GetLicenseHistoryAsync(CancellationToken cancellationToken = default);
}