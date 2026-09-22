using Erp.Application.Features.Core.Tenants.GetTenantListForLogin;
using Erp.Application.Features.Core.Tenants.RegisterTenant;
using Erp.Shared.Contracts.Common;
using MediatR;

namespace Erp.Api.Endpoints;

/// <summary>
/// مجموعه اندپوینت‌های مربوط به مدیریت شرکت‌ها (Tenants).
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۲، بخش ۶ (ثبت‌نام اولین شرکت) و سند ۱۴ (نصب On-Premise تک‌شرکتی):</b></para>
/// <para><b>معماری لایهٔ نازک (Thin Layer):</b></para>
/// این کلاس صرفاً مسئول <b>مسیریابی (Routing)</b> و <b>نگاشت درخواست/پاسخ</b> است.
/// هیچ منطق کسب‌وکاری در این لایه پیاده‌سازی نشده است. تمام عملیات‌ها از طریق
/// <see cref="ISender"/> به <c>Command</c>/<c>Query</c>های مربوطه در لایهٔ
/// <see cref="Erp.Application"/> ارسال شده و نتیجهٔ حاصل از <see cref="Result"/>
/// یا <see cref="Result{T}"/> به کد وضعیت HTTP مناسب نگاشت می‌شود.
/// <para/>
/// <b>ساختار گروه‌بندی (طبق سبک استاندارد پروژه):</b>
/// تمام اندپوینت‌های این ماژول زیر یک گروه اصلی <c>/api/v1/tenants</c> قرار گرفته‌اند.
/// متد اصلی <see cref="MapTenantEndpoints"/> صرفاً مسئول فراخوانی متدهای خصوصی
/// تخصصی هر بخش است — این الگو در تمام ماژول‌های پروژه (مانند
/// <see cref="InventoryEndpoints"/>) رعایت شده است.
/// <para/>
/// <b>⚠️ نکتهٔ امنیتی مهم (استثنای عمدی):</b>
/// دو اندپوینت این ماژول (<c>/register</c> و <c>/for-login</c>) عمداً <b>بدون
/// <c>RequireAuthorization()</c></b> تعریف شده‌اند، زیرا:
/// <list type="bullet">
/// <item><c>/register</c>: برای ثبت‌نام اولین شرکت است و کاربر هنوز توکنی ندارد.</item>
/// <item><c>/for-login</c>: برای دریافت لیست شرکت‌ها پیش از ورود است و کاربر هنوز
/// احراز هویت نشده است.</item>
/// </list>
/// این دو اندپوینت، تنها استثناهای امنیتی این ماژول هستند و این تصمیم به‌صورت
/// کاملاً آگاهانه و مستند شده اتخاذ شده است (سند ۱۴، نصب On-Premise تک‌شرکتی).
/// </remarks>
public static class TenantEndpoints
{
    /// <summary>
    /// ثبت تمام اندپوینت‌های ماژول Tenants در مسیریاب (Router).
    /// </summary>
    /// <param name="app">نمونهٔ <see cref="IEndpointRouteBuilder"/> برای افزودن مسیرها.</param>
    /// <remarks>
    /// این متد طبق سبک استاندارد پروژه، صرفاً مسئول فراخوانی متدهای خصوصی
    /// تخصصی است. هر متد خصوصی، مسئولیت یک گروه از اندپوینت‌ها را بر عهده دارد.
    /// </remarks>
    public static void MapTenantEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/tenants")
                       .WithTags("Tenants");

        MapRegisterTenantEndpoint(group);
        MapGetTenantListForLoginEndpoint(group);
    }

    // ================================================================
    // #region ثبت‌نام اولین شرکت (Register Tenant)
    // ================================================================

    /// <summary>
    /// ثبت اندپوینت مربوط به ثبت‌نام اولین شرکت.
    /// </summary>
    /// <param name="group">گروه مسیریابی ماژول Tenants.</param>
    /// <remarks>
    /// <para><b>سناریو (طبق سند ۲، بخش ۶ و سند ۱۴):</b></para>
    /// این Endpoint برای ثبت‌نام اولین شرکت در سیستم استفاده می‌شود.
    /// طبق سند ۱۴ (نصب On-Premise تک‌شرکتی)، این عملیات فقط یک‌بار قابل انجام است.
    /// پس از ثبت‌نام اولیه، درخواست‌های بعدی با پیام خطای مناسب رد می‌شوند.
    /// <para/>
    /// <b>⚠️ چرا این Endpoint بدون <c>RequireAuthorization()</c> است:</b>
    /// <list type="bullet">
    /// <item>کاربر هنوز هیچ توکنی ندارد (اولین بار است که سیستم راه‌اندازی می‌شود).</item>
    /// <item>امنیت این Endpoint از طریق چک «وجود Tenant» در
    /// <see cref="RegisterTenantHandler"/> تضمین می‌شود.</item>
    /// <item>این یک استثنای عمدی و آگاهانه است که در سند ۱۴ مستند شده است.</item>
    /// </list>
    /// <para/>
    /// <b>پاسخ‌های HTTP:</b>
    /// <list type="bullet">
    /// <item><b>201 Created:</b> در صورت موفقیت، به‌همراه اطلاعات Tenant و Admin.</item>
    /// <item><b>400 Bad Request:</b> در صورت خطای Business (مانند وجود Tenant قبلی یا Subdomain تکراری).</item>
    /// </list>
    /// </remarks>
    private static void MapRegisterTenantEndpoint(IEndpointRouteBuilder group)
    {
        group.MapPost("/register", async (
            RegisterTenantCommand command,
            ISender sender,
            CancellationToken ct) =>
        {
            var result = await sender.Send(command, ct);

            // ================================================================
            // نگاشت نتیجه به پاسخ HTTP مناسب
            // ================================================================
            // ⚠️ استفاده از <see cref="ErrorResponse"/> استاندارد پروژه
            // (با فیلد "message") به‌جای Anonymous Object.
            // ================================================================
            return result.IsSuccess
                ? Results.Created($"/api/v1/tenants/{result.Value!.TenantId}", result.Value)
                : Results.BadRequest(new ErrorResponse(
                    "TENANT_REGISTER_FAILED",
                    result.ErrorMessage!));
        })
        .WithName("RegisterTenant")
        .WithSummary("ثبت‌نام اولین شرکت")
        .WithDescription("اولین شرکت را در سیستم ثبت‌نام می‌کند (On-Premise تک‌شرکتی). " +
                         "پس از ثبت‌نام اولیه، این Endpoint دیگر قابل استفاده نیست.")
        .Produces<RegisterTenantResponse>(StatusCodes.Status201Created)
        .Produces<ErrorResponse>(StatusCodes.Status400BadRequest);
    }

    // ================================================================
    // #endregion
    // ================================================================

    // ================================================================
    // #region دریافت لیست شرکت‌ها برای ورود (Get Tenant List For Login)
    // ================================================================

    /// <summary>
    /// ثبت اندپوینت مربوط به دریافت لیست شرکت‌ها برای صفحهٔ ورود.
    /// </summary>
    /// <param name="group">گروه مسیریابی ماژول Tenants.</param>
    /// <remarks>
    /// <para><b>سناریو (طبق سند ۲، بخش ۶):</b></para>
    /// کاربر برای ورود به سیستم، ابتدا باید شرکت خود را انتخاب کند. این Endpoint
    /// لیست شرکت‌های موجود را برای نمایش در Dropdown/ComboBox صفحهٔ ورود بازمی‌گرداند.
    /// <para/>
    /// <b>⚠️ چرا این Endpoint بدون <c>RequireAuthorization()</c> است:</b>
    /// <list type="bullet">
    /// <item>کاربر هنوز احراز هویت نشده است (در حال ورود است).</item>
    /// <item>این Endpoint فقط اطلاعات عمومی شرکت‌ها (نام و شناسه) را بازمی‌گرداند.</item>
    /// <item>هیچ اطلاعات حساسی (مانند رمز عبور یا اطلاعات محرمانه) افشا نمی‌شود.</item>
    /// <item>این یک استثنای عمدی و آگاهانه است که در سند ۲ مستند شده است.</item>
    /// </list>
    /// <para/>
    /// <b>پاسخ‌های HTTP:</b>
    /// <list type="bullet">
    /// <item><b>200 OK:</b> لیست شرکت‌ها (حتی اگر خالی باشد).</item>
    /// </list>
    /// </remarks>
    private static void MapGetTenantListForLoginEndpoint(IEndpointRouteBuilder group)
    {
        group.MapGet("/for-login", async (
            ISender sender,
            CancellationToken ct) =>
        {
            var result = await sender.Send(new GetTenantListForLoginQuery(), ct);
            return Results.Ok(result.Value);
        })
        .WithName("GetTenantListForLogin")
        .WithSummary("دریافت لیست شرکت‌ها برای ورود")
        .WithDescription("لیست شرکت‌های موجود در سیستم را برای انتخاب در صفحهٔ ورود بازمی‌گرداند.")
        .Produces<List<TenantOptionDto>>(StatusCodes.Status200OK);
    }

    // ================================================================
    // #endregion
    // ================================================================
}