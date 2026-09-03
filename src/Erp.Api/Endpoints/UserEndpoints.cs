using Erp.Application.Features.Core.Users.AssignRole;
using Erp.Application.Features.Core.Users.CreateUser;
using Erp.Application.Features.Core.Users.DeactivateUser;
using ApplicationResponse = Erp.Application.Features.Core.Users.CreateUser.CreateUserResponse;
using SharedResponse = Erp.Shared.Contracts.Users.CreateUserResponse;
using Erp.Shared.Constants;
using MediatR;

namespace Erp.Api.Endpoints;

/// <remarks>
/// چرا هر Endpoint یک Policy متفاوت از کلاس Permissions دارد (نه فقط
/// RequireAuthorization() ساده): طبق طراحی PermissionPolicyProvider، رشته‌ی
/// Policy مستقیماً همان Permission Code است — این‌جا از ثابت‌های Permissions
/// (نه رشته‌ی خام) استفاده می‌شود تا اگر روزی کد یک Permission در کلاس
/// Permissions تغییر کرد، این Endpoint هم خودکار (بدون فراموشی احتمالی)
/// همگام بماند — دقیقاً همان مزیت Type-Safety که در کامنت خود کلاس
/// Permissions توضیح داده شد.
/// </remarks>
public static class UserEndpoints
{
    public static void MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/users").WithTags("Users");


        group.MapPost("/", async (
            Erp.Shared.Contracts.Users.CreateUserRequest request, // ⬅️ ورودی از Shared می‌آید
            ISender sender, CancellationToken ct) =>
        {
            // چرا اینجا یک Command داخلی جداگانه ساخته می‌شود (نه پاس دادن مستقیم
            // Request به sender.Send): طبق همون تفکیک Entity→Application→Contract
            // — Command داخلی (CreateUserCommand) مال دنیای MediatR/Application
            // است؛ Request از دنیای HTTP/Shared می‌آید؛ این دو باید همیشه صریح از
            // هم تبدیل شوند، نه اینکه یکی به‌جای دیگری استفاده شود.
            var command = new Erp.Application.Features.Core.Users.CreateUser.CreateUserCommand(
                request.Username, request.Password, request.FirstName, request.LastName,
                request.Email, request.PersonnelCode, request.RoleIds);

            var result = await sender.Send(command, ct);

            if (!result.IsSuccess)
                return Results.BadRequest(new Erp.Shared.Contracts.Common.ErrorResponse("USER_CREATE_FAILED", result.ErrorMessage!));

            // چرا این خط دقیقاً همان Mapping نهایی است که کل این سوال را حل می‌کند:
            // خروجی داخلی Application (ApplicationResponse) اینجا، و فقط اینجا،
            // به قرارداد عمومی HTTP (SharedResponse) تبدیل می‌شود.
            var response = new SharedResponse(result.Value!.UserId, result.Value.Username);

            return Results.Created($"/api/v1/users/{response.UserId}", response);
        })
        .RequireAuthorization(Permissions.Core.User_Manage)
        .WithName("CreateUser")
        .Produces<SharedResponse>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest);

        group.MapPost("/{userId:guid}/roles", async (
            Guid userId, AssignRoleRequestBody body, ISender sender, CancellationToken ct) =>
        {
            var command = new AssignRoleCommand(userId, body.RoleId);
            var result = await sender.Send(command, ct);
            return result.IsSuccess
                ? Results.NoContent()
                : Results.BadRequest(new { error = result.ErrorMessage });
        })
        .RequireAuthorization(Permissions.Core.Role_Manage)
        .WithName("AssignRoleToUser")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status400BadRequest);

        group.MapPost("/{userId:guid}/deactivate", async (
            Guid userId, ISender sender, CancellationToken ct) =>
        {
            var command = new DeactivateUserCommand(userId);
            var result = await sender.Send(command, ct);
            return result.IsSuccess
                ? Results.NoContent()
                : Results.BadRequest(new { error = result.ErrorMessage });
        })
        .RequireAuthorization(Permissions.Core.User_Manage)
        .WithName("DeactivateUser")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status400BadRequest);
    }
}

/// <summary>
/// چرا این DTO جدا از خود Command تعریف شده: چون UserId در مسیر URL
/// (Route Parameter) می‌آید نه در Body، ولی خود Command هر دو مقدار
/// (UserId و RoleId) را با هم نیاز دارد — این یک Body کوچک و اختصاصی فقط
/// برای دریافت RoleId از JSON درخواست است.
/// </summary>
public sealed record AssignRoleRequestBody(Guid RoleId);