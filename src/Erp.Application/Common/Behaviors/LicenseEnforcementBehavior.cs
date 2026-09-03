using Erp.Application.Common.Attributes;
using Erp.Application.Common.Exceptions;
using Erp.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Reflection;

namespace Erp.Application.Common.Behaviors;

/// <summary>
/// یک لایه‌ی میانی (Pipeline Behavior) در MediatR که پیش از اجرای هر Command یا Query،
/// سطح اشتراک (Subscription Plan) Tenant جاری را با سطح موردنیاز آن عملیات مقایسه می‌کند
/// — مطابق با الزامات سند ۱۴ (بخش ۷).
/// </summary>
/// <remarks>
/// <para><b>ارزش کسب‌وکار (Business Value):</b></para>
/// این Behavior، سنگ‌بنای <b>مدل درآمدی (Revenue Model)</b> و <b>تفکیک قابلیت‌ها (Feature Toggling)</b>
/// در سطح پلتفرم است. با اعمال این محدودیت‌ها در لایه‌ی Application (نه صرفاً در UI)،
/// اطمینان حاصل می‌شود که:
/// <list type="bullet">
/// <item>شرکت‌ها نمی‌توانند به ماژول‌هایی دسترسی داشته باشند که برای آن هزینه‌ای پرداخت نکرده‌اند.</item>
/// <item>امنیت و انطباق با قراردادهای تجاری (Commercial Compliance) در سطح هسته‌ی سیستم
/// (Core Domain) تضمین می‌شود، نه صرفاً با مخفی‌کردن دکمه‌ها در رابط کاربری.</item>
/// <item>توسعه‌دهندگان در آینده، اگر یک ویژگی جدید (مثلاً ماژول BI) به سیستم اضافه کنند،
/// با افزودن یک Attribute ساده به Command آن، به‌طور خودکار تحت پوشش قوانین تجاری
/// (Business Rules) قرار می‌گیرند و نیازی به پیاده‌سازی مجدد چک‌های دسترسی ندارند.</item>
/// </list>
///
/// <para><b>الگوی معماری (Cross-Cutting Concern):</b></para>
/// این کلاس به‌عنوان یک <b>دغدغه‌ی عرضی (Cross-Cutting Concern)</b> در پوشش‌دهنده‌ی
/// (Pipeline) MediatR قرار گرفته است. این طراحی تضمین می‌کند که:
/// <list type="number">
/// <item>هیچ توسعه‌دهنده‌ای (حتی در آینده و در ماژول‌های جدید) نمی‌تواند فراموش کند
/// که محدودیت پلن را اعمال کند — چون این Behavior به‌طور خودکار برای <b>همه</b>
/// درخواست‌ها اجرا می‌شود.</item>
/// <item>منطق دسترسی از منطق اصلی کسب‌وکار (Handlers) کاملاً جدا (Decoupled) می‌ماند
/// و Single Responsibility Principle را نقض نمی‌کند.</item>
/// </list>
///
/// <para><b>اصلاحات معماری اعمال‌شده (معادل RegisterTenantHandler):</b></para>
/// برخلاف نسخه‌ی اولیه‌ی این کلاس که در مستندات اولیه (سند ۱۴) مستقیماً به
/// <c>ErpDbContext</c> وابسته بود، این نسخه از <see cref="IApplicationDbContext"/>
/// استفاده می‌کند. این تغییر، قانون <b>جهت‌دهی وابستگی‌ها (Dependency Inversion)</b>
/// در معماری Clean Architecture (سند ۱، بخش ۳) را رعایت می‌کند و لایه‌ی Application
/// را از وابستگی مستقیم به جزئیات زیرساختی (Infrastructure) بی‌نیاز می‌سازد.
///
/// <para><b>چرا از <c>IgnoreQueryFilters()</c> استفاده نشده است؟</b></para>
/// موجودیت <see cref="Tenant"/> (بر خلاف موجودیت‌های عملیاتی مانند <see cref="Product"/>
/// یا <see cref="StockMovement"/>) از کلاس پایه‌ی <see cref="AuditableEntity"/>
/// ارث‌بری می‌کند، نه از <see cref="TenantEntity"/>. بنابراین، فیلتر سراسری
/// چندمستأجری (Tenant Query Filter) روی جدول Tenants اعمال نمی‌شود.
/// در نتیجه، جستجوی Tenant جاری با <c>tenantId</c> دریافتی از JWT (از طریق
/// <see cref="ITenantProvider"/>) نیازی به غیرفعال‌سازی فیلترها ندارد و مستقیماً
/// قابل انجام است.
/// </remarks>
public sealed class LicenseEnforcementBehavior<TRequest, TResponse>(
    ITenantProvider tenantProvider,
    IApplicationDbContext dbContext)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        // ۱. بررسی وجود Attribute محدودیت‌پلن روی درخواست جاری
        var requiredPlanAttr = typeof(TRequest).GetCustomAttribute<RequiresPlanAttribute>();
        if (requiredPlanAttr is null)
            return await next(); // عملیات آزاد (بدون محدودیت اشتراک)

        // ۲. دریافت TenantId کاربر لاگین‌شده از Context امن (JWT)
        var tenantId = tenantProvider.GetCurrentTenantId();

        // ۳. دریافت سطح اشتراک فعلی Tenant از دیتابیس (Cache خواندنی)
        //    نکته: این مقدار صرفاً یک Cache است؛ منبع حقیقت آن در LicenseGrant هاست.
        var currentPlan = await dbContext.Tenants
            .Where(t => t.Id == tenantId)
            .Select(t => t.SubscriptionPlan)
            .FirstAsync(cancellationToken);

        // ۴. مقایسه‌ی سطح فعلی با سطح موردنیاز
        //    ترتیب صعودی Enum (Free=0, Basic=1, Pro=2, Enterprise=3) تضمین می‌کند
        //    که عملگر < دقیقاً نشان‌دهنده‌ی «دسترسی کمتر از حد مجاز» باشد.
        if (currentPlan < requiredPlanAttr.MinimumPlan)
        {
            // ۵. اگر دسترسی کافی نبود، یک Exception اختصاصی پرتاب می‌شود
            //    این Exception توسط GlobalExceptionHandler (سند ۷) به پاسخ HTTP
            //    با کد وضعیت 403 (Forbidden) یا 402 (Payment Required) تبدیل می‌شود.
            throw new PlanRestrictionException(
                $"این قابلیت فقط در پلن {requiredPlanAttr.MinimumPlan} یا بالاتر در دسترس است.");
        }

        // ۶. در صورت احراز مجوز، اجرای Handler اصلی
        return await next();
    }
}