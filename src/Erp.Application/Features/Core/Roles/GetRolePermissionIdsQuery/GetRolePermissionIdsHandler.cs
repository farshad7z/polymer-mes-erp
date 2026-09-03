using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Core.Roles.GetRolePermissionIds;

public sealed class GetRolePermissionIdsHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetRolePermissionIdsQuery, Result<List<Guid>>>
{
    public async Task<Result<List<Guid>>> Handle(
        GetRolePermissionIdsQuery request, CancellationToken cancellationToken)
    {
        var permissionIds = await dbContext.RolePermissions
            .Where(rp => rp.RoleId == request.RoleId)
            .Select(rp => rp.PermissionId)
            .ToListAsync(cancellationToken);

        return Result<List<Guid>>.Success(permissionIds);
    }
}