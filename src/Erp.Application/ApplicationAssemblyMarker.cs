namespace Erp.Application;

/// <summary>
/// یک کلاس نشانگر (Marker) خالی برای کمک به MediatR و FluentValidation 
/// جهت پیدا کردن اسمبلی (Assembly) لایه‌ی Application هنگام ثبت سرویس‌ها در Program.cs.
/// </summary>
/// <remarks>
/// <para><b>چرا این کلاس بهتر از استفاده از <c>typeof(RegisterTenantCommand)</c> است؟</b></para>
/// اگر روزی <see cref="RegisterTenantCommand"/> حذف یا جابه‌جا شود، تمام رجیستری‌های
/// Assembly-Scanning (مثل <c>AddValidatorsFromAssembly</c>) که به آن وابسته بودند
/// می‌شکنند. این Marker مستقل از هر Feature خاص است و همیشه پابرجا می‌ماند.
/// <para/>
/// <b>چرا این کلاس لازم است؟</b>
/// چون لایه‌ی API نباید مستقیماً به کلاس‌های Handler ارجاع دهد (برای حفظ
/// Clean Architecture و جلوگیری از وابستگی‌های معکوس)، از این کلاس خالی
/// به‌عنوان یک "لنگر" برای دستیابی به <c>typeof(...).Assembly</c> استفاده می‌کنیم.
/// </remarks>
public sealed class ApplicationAssemblyMarker;