using Erp.Application.Features.Core.Tenants.GetTenantListForLogin;
using Erp.Application.Features.Core.Tenants.RegisterTenant;
using MediatR;

namespace Erp.Api.Endpoints;

public static class TenantEndpoints
{
    public static void MapTenantEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/tenants")
            .WithTags("Tenants");
        // چرا اینجا RequireAuthorization() نیست: ثبت‌نام شرکت جدید باید
        // بدون نیاز به توکن قابل‌دسترسی باشد (طبیعتاً کاربر هنوز توکنی ندارد) —
        // این تنها Endpoint سراسری این ماژول است که عمداً بدون Authorize می‌ماند.

        group.MapPost("/register", async (
            RegisterTenantCommand command, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(command, ct);

            return result.IsSuccess
                ? Results.Created($"/api/v1/tenants/{result.Value!.TenantId}", result.Value)
                : Results.BadRequest(new { error = result.ErrorMessage });
        })
        .WithName("RegisterTenant")
        .Produces<RegisterTenantResponse>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest);

        // این متد رو به کلاس TenantEndpoints موجود اضافه کن:

        group.MapGet("/for-login", async (ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new GetTenantListForLoginQuery(), ct);
            return Results.Ok(result.Value);
        })
        // چرا هیچ .RequireAuthorization() اینجا نیست (تنها Endpoint دیگر پروژه با این استثنا،
        // کنار /register): این Endpoint دقیقاً باید پیش از احراز هویت در دسترس باشد.
        .WithName("GetTenantListForLogin");
    }


}