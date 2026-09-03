namespace Erp.Shared.Contracts.Licensing;

/// <summary>
/// قراردادهای HTTP ماژول لایسنسینگ — طبق سند ۱۴، مرز مشترک بین Erp.Api و Erp.Web.
/// </summary>
/// <remarks>
/// چرا این Contract ها با DTO های داخلی Erp.Application
/// (مثل InstallationInfoDto در GetInstallationInfoQuery) یکی نیستند: طبق
/// همون اصل تکرارشونده در RoleContracts/UserContracts — این‌ها مرز پایدار
/// API هستند؛ اگر فردا مثلاً InstallationInfoDto داخلی یک فیلد
/// دیباگ‌محور اضافه کند، نباید بدون تصمیم آگاهانه در Response عمومی HTTP ظاهر شود.
/// </remarks>
public sealed record InstallationInfoResponse(
    Guid InstallationId, string CurrentPlan, DateTime? LatestLicenseExpiresAt);

public sealed record ApplyLicenseRequest(string LicenseToken);
public sealed record ApplyLicenseResponse(string PlanName);

public sealed record LicenseHistoryItemResponse(
    DateTime AppliedAt, string Status, string? PlanName, string? RejectionReason);