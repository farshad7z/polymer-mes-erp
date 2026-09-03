using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Domain.Entities.Core;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Core.Licensing.GetInstallationInfo;

public sealed class GetInstallationInfoHandler(IApplicationDbContext dbContext, ITenantProvider tenantProvider)
    : IRequestHandler<GetInstallationInfoQuery, Result<InstallationInfoDto>>
{
    public async Task<Result<InstallationInfoDto>> Handle(
        GetInstallationInfoQuery request, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.GetCurrentTenantId();

        var installation = await dbContext.LicenseInstallations
            .FirstOrDefaultAsync(li => li.TenantId == tenantId, cancellationToken);

        if (installation is null)
            return Result<InstallationInfoDto>.Failure("اطلاعات نصب یافت نشد.");

        var tenant = await dbContext.Tenants
            .FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken);

        var latestAppliedGrant = await dbContext.LicenseGrants
            .Where(g => g.LicenseInstallationId == installation.Id && g.Status == LicenseGrantStatus.Applied)
            .OrderByDescending(g => g.AppliedAt)
            .FirstOrDefaultAsync(cancellationToken);

        return Result<InstallationInfoDto>.Success(new InstallationInfoDto(
            installation.Id,
            tenant!.SubscriptionPlan.ToString(),
            latestAppliedGrant?.ExpiresAtUtc));
    }
}