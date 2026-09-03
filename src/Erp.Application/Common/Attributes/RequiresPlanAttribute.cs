using Erp.Domain.Entities.Core;

namespace Erp.Application.Common.Attributes;

/// <summary>
/// یک Attribute (برچسب) که روی کلاس‌های Command یا Query قرار می‌گیرد و
/// مشخص می‌کند اجرای این عملیات، حداقل به چه پلن اشتراکی نیاز دارد.
/// </summary>
/// <remarks>
/// 🎯 سناریوی کسب‌وکار:
/// فرض کنید ERP ما سه پلن اشتراک دارد: Basic، Pro و Enterprise.
/// قابلیت «مدیریت انبار» در همه‌ی پلن‌ها هست، اما قابلیت «گزارش‌گیری BI پیشرفته»
/// فقط در پلن Enterprise موجود است.
///
/// به‌جای اینکه در تک‌تک Handlerها بنویسیم:
///   "if (tenant.Plan != Enterprise) throw new Exception(...)"
/// که هم تکراری است و هم فراموش‌شدنی، این Attribute را یک‌بار بالای کلاس Command می‌گذاریم:
///
///   [RequiresPlan(SubscriptionPlan.Enterprise)]
///   public sealed record GenerateAdvancedReportCommand(...) : IRequest<Result<ReportDto>>;
///
/// و `LicenseEnforcementBehavior` (یک MediatR Pipeline Behavior) به‌صورت خودکار
/// قبل از رسیدن درخواست به Handler، پلن فعلی Tenant را چک می‌کند.
/// اگر پلن کافی نباشد، PlanRestrictionException پرتاب می‌شود و Handler اصلاً اجرا نمی‌شود.
///
/// 🎯 سناریوی امنیتی:
/// این بررسی در سطح سرور (نه کلاینت) انجام می‌شود. حتی اگر یک کاربر با دستکاری
/// فرانت‌اند، دکمه‌ی «گزارش BI» را در پلن Basic فعال نگه دارد، سرور درخواست را
/// با خطای 402 (Payment Required) رد می‌کند.
///
/// ⚠️ چرا این Attribute فقط روی کلاس (Class) مجاز است، نه متد یا Property:
/// چون در الگوی Vertical Slice، هر Command/Query یک کلاس مستقل است (نه متدی
/// داخل یک Service بزرگ). پس محدودیت پلن همیشه در سطح «کل عملیات» تعریف می‌شود،
/// نه در سطح یک متد خاص.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class RequiresPlanAttribute(SubscriptionPlan minimumPlan) : Attribute
{
    /// <summary>
    /// حداقل پلن اشتراکی که برای اجرای این عملیات لازم است.
    /// اگر پلن فعلی Tenant کمتر از این مقدار باشد، عملیات رد می‌شود.
    /// </summary>
    public SubscriptionPlan MinimumPlan { get; } = minimumPlan;
}