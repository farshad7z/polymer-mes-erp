namespace Erp.Web.DesignSystem.Components;

/// <summary>
/// انواع وضعیت استاندارد در Polymer-MES — طبق بخش ۷ پرامپت Design System.
/// </summary>
/// <remarks>
/// <para><b>چرا این Enum جدا تعریف شد (نه Inline در PmesStatusBadge):</b></para>
/// این Enum در مکان‌های مختلفی استفاده می‌شود:
/// <list type="bullet">
/// <item>در کامپوننت <see cref="PmesStatusBadge"/> برای نمایش.</item>
/// <item>در منطق Business برای تعیین وضعیت (مثلاً User.IsActive).</item>
/// <item>در کامپوننت‌های آینده (مثل PmesStatusIcon، PmesStatusChip).</item>
/// </list>
/// تعریف جداگانه، امکان استفاده‌ی مشترک را فراهم می‌کند.
/// </remarks>
public enum PmesStatusKind
{
    /// <summary>وضعیت خنثی — پیش‌فرض.</summary>
    Neutral,

    /// <summary>وضعیت موفق (سبز).</summary>
    Success,

    /// <summary>وضعیت هشدار (زرد/کهربایی).</summary>
    Warning,

    /// <summary>وضعیت خطا (قرمز).</summary>
    Error,

    /// <summary>وضعیت اطلاع‌رسانی (آبی).</summary>
    Info
}