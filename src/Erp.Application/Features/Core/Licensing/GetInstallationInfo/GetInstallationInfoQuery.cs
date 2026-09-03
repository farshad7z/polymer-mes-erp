using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Core.Licensing.GetInstallationInfo;

/// <summary>
/// درخواست اطلاعات نصب — طبق سند ۱۴ (سناریو ۱۰.۱)، این همان Installation
/// ID ای است که Admin باید برای پشتیبانی/فروشنده ارسال کند تا لایسنس صادر شود.
/// </summary>
public sealed record GetInstallationInfoQuery : IRequest<Result<InstallationInfoDto>>;

public sealed record InstallationInfoDto(
    Guid InstallationId, string CurrentPlan, DateTime? LatestLicenseExpiresAt);