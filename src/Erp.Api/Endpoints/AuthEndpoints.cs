using Erp.Application.Features.Core.Auth.Login;
using Erp.Application.Features.Core.Auth.RefreshTokenCommand; // 👈 اضافه شده برای RefreshTokenCommand
using MediatR;


namespace Erp.Api.Endpoints;

/// <summary>
/// تعریف Endpoint های مربوط به احراز هویت (Login و Refresh Token).
/// </summary>
public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/auth").WithTags("Auth");

        // =================================================================
        // ۱. Endpoint ورود (Login)
        // =================================================================
        group.MapPost("/login", async (LoginCommand command, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(command, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : Results.BadRequest(new { error = result.ErrorMessage });
        })
        .WithName("Login")
        .Produces<LoginResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest);

        // =================================================================
        // ۲. Endpoint تعویض توکن (Refresh Token)
        // =================================================================
        // 🎯 سناریو: وقتی Access Token کاربر منقضی می‌شود (معمولاً بعد از ۳۰ دقیقه)،
        // به‌جای اینکه کاربر مجبور شود دوباره نام کاربری و رمز عبور را وارد کند،
        // از Refresh Token (که عمر طولانی‌تری دارد، مثلاً ۷ روز) استفاده می‌کند
        // تا یک Access Token جدید دریافت کند. این تجربه کاربری را بهبود می‌دهد
        // و امنیت را حفظ می‌کند (چون رمز عبور در هر درخواست ارسال نمی‌شود).
        group.MapPost("/refresh-token", async (
            RefreshTokenCommand command, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(command, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : Results.Unauthorized(); // 👈 اگر Refresh Token نامعتبر یا منقضی باشد
        })
        .WithName("RefreshToken")
        .Produces<RefreshTokenResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized);
    }
}