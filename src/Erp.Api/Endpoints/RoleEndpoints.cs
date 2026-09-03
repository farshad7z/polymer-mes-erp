using Erp.Application.Common.Interfaces;
using Erp.Application.Features.Core.Permissions.GetPermissionsGroupedByModule;
using Erp.Application.Features.Core.Roles.CreateRole;
using Erp.Application.Features.Core.Roles.GetRoleList;
using Erp.Application.Features.Core.Roles.GetRolePermissionIds;
using Erp.Application.Features.Core.Roles.UpdateRolePermissions;
using Erp.Shared.Constants;
using Erp.Shared.Contracts.Common;
using Erp.Shared.Contracts.Roles;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Api.Endpoints;

public static class RoleEndpoints
{
    public static void MapRoleEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/roles").WithTags("Roles");

        group.MapGet("/", async (ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new GetRoleListQuery(), ct);
            return Results.Ok(result.Value);
        })
        .RequireAuthorization(Permissions.Core.Role_Manage)
        .WithName("GetRoleList");

        group.MapPost("/", async (CreateRoleCommand command, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(command, ct);
            return result.IsSuccess
                ? Results.Created($"/api/v1/roles/{result.Value!.RoleId}", result.Value)
                : Results.BadRequest(new ErrorResponse("ROLE_CREATE_FAILED", result.ErrorMessage!));
        })
        .RequireAuthorization(Permissions.Core.Role_Manage)
        .WithName("CreateRole");

        group.MapGet("/{roleId:guid}/permission-ids", async (
            Guid roleId, ISender sender, IApplicationDbContext dbContext, CancellationToken ct) =>
        {
            var result = await sender.Send(new GetRolePermissionIdsQuery(roleId), ct);
            if (!result.IsSuccess)
                return Results.BadRequest(new ErrorResponse("ROLE_NOT_FOUND", result.ErrorMessage!));

            var role = await dbContext.Roles.FirstAsync(r => r.Id == roleId, ct);
            var rowVersion = dbContext.Entry(role).Property<uint>("xmin").CurrentValue;

            return Results.Ok(new RolePermissionIdsResponse(result.Value!, rowVersion));
        })
        .RequireAuthorization(Permissions.Core.Role_Manage)
        .WithName("GetRolePermissionIds");

        group.MapPut("/{roleId:guid}/permissions", async (
            Guid roleId, UpdateRolePermissionsRequest body, ISender sender, CancellationToken ct) =>
        {
            var command = new UpdateRolePermissionsCommand(roleId, body.PermissionIds, body.ExpectedRowVersion);
            var result = await sender.Send(command, ct);
            return result.IsSuccess
                ? Results.NoContent()
                : Results.Conflict(new ErrorResponse("ROLE_UPDATE_CONFLICT", result.ErrorMessage!));
        })
        .RequireAuthorization(Permissions.Core.Role_Manage)
        .WithName("UpdateRolePermissions");

        group.MapGet("/permissions", async (ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new GetPermissionsGroupedByModuleQuery(), ct);
            return Results.Ok(result.Value);
        })
        .RequireAuthorization(Permissions.Core.Role_Manage)
        .WithName("GetAllPermissionsGroupedByModule");
    }
}