using Erp.Application.Features.Core.Licensing.ApplyLicense;
using Erp.Application.Features.Core.Licensing.GetInstallationInfo;
using Erp.Application.Features.Core.Licensing.GetLicenseHistory;
using Erp.Shared.Constants;
using MediatR;

namespace Erp.Api.Endpoints;

public static class LicensingEndpoints
{
    public static void MapLicensingEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/licensing").WithTags("Licensing");

        group.MapGet("/installation", async (ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new GetInstallationInfoQuery(), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.BadRequest(new { error = result.ErrorMessage });
        })
        .RequireAuthorization(Permissions.Licensing.Installation_View)
        .WithName("GetInstallationInfo");

        group.MapPost("/apply", async (ApplyLicenseCommand command, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(command, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : Results.BadRequest(new { error = result.ErrorMessage });
        })
        .RequireAuthorization(Permissions.Licensing.Grant_Apply)
        .WithName("ApplyLicense");

        group.MapGet("/history", async (ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new GetLicenseHistoryQuery(), ct);
            return Results.Ok(result.Value);
        })
        .RequireAuthorization(Permissions.Licensing.Grant_View)
        .WithName("GetLicenseHistory");
    }
}