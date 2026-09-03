using Erp.Domain.Common;

namespace Erp.Domain.Entities.Core;

/// <summary>
/// یک نقش دلخواه در سطح یک شرکت مشخص — پایه‌ی مدل RBAC پویا و قابل‌تنظیم پروژه.
/// </summary>
/// <remarks>
/// چرا TenantEntity (نه Entity سراسری): هر شرکت نقش‌های خودش را مستقل تعریف
/// می‌کند (مثلاً «مدیر تولید» تو یک شرکت پلیمر، «مسئول انبار دارو» تو یک
/// شرکت دیگر) — این دقیقاً همان چیزی است که «دسترسی پویا» را طبق سند ۲
/// (بخش ۷) ممکن می‌کند: به‌جای یک لیست نقش ثابت و سخت‌کدشده در برنامه، هر
/// Admin از پنل مدیریتی، نقش دلخواه خودش را می‌سازد و ترکیب دلخواهی از
/// Permission ها را بهش می‌دهد.
///
/// سناریوی مرتبط (سند ۲، بخش ۶، سناریو ۱): موقع ثبت‌نام شرکت جدید، چند نقش
/// پیش‌فرض (از یک Template سراسری) کپی می‌شوند — از جمله یک نقش با
/// IsSystemRole=true به اسم «Admin».
/// </remarks>
public class Role : TenantEntity
{
    /// <summary>نام نمایشی نقش، دلخواه Admin هر شرکت.</summary>
    public string Name { get; private set; } = default!;

    /// <summary>
    /// آیا این یک نقش پیش‌فرض سیستمی است (مثل «Admin»).
    /// چرا این فیلد لازم است: بدون این محافظت، یک Admin می‌تواند به‌اشتباه
    /// (یا با نیت بد) نقش Admin خودش را حذف یا دسترسی‌هایش را خالی کند و کل
    /// شرکت را از دسترسی مدیریتی محروم کند — این فیلد در لایه Application
    /// (Handler حذف/ویرایش نقش) چک می‌شود تا چنین عملیاتی روی نقش‌های
    /// IsSystemRole=true اصلاً رد شود.
    /// </summary>
    public bool IsSystemRole { get; private set; }

    private Role() { }

    /// <param name="name">نام نقش؛ نباید خالی باشد.</param>
    /// <param name="isSystemRole">پیش‌فرض false — فقط نقش‌های Seed‌شده هنگام Onboarding این مقدار را true دریافت می‌کنند.</param>
    public static Role Create(string name, bool isSystemRole = false)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام نقش نمی‌تواند خالی باشد.", nameof(name));

        return new Role
        {
            Name = name,
            IsSystemRole = isSystemRole,
            CreatedAt = DateTime.UtcNow
        };
    }

    // این متد رو به کلاس Role اضافه کن، بعد از Create:

    /// <summary>
    /// این متد هیچ فیلد بیزینسی واقعی را تغییر نمی‌دهد — تنها هدفش این است که
    /// EF Core را مجبور کند یک دستور UPDATE واقعی روی این رکورد اجرا کند، تا
    /// چک Concurrency (بخش پایین) واقعاً فعال شود.
    /// </summary>
    /// <remarks>
    /// چرا این متد لازم است (نکته‌ی فنی ظریف Concurrency در EF Core): اگر
    /// UpdateRolePermissionsHandler فقط RolePermission ها را تغییر دهد و هیچ
    /// فیلدی از خود Role را عوض نکند، EF Core اصلاً یک دستور UPDATE برای جدول
    /// Roles صادر نمی‌کند — و بدون آن دستور UPDATE، مقایسه‌ی xmin (توکن
    /// Concurrency، پایین) هرگز اتفاق نمی‌افتد. این متد با به‌روزرسانی
    /// UpdatedAt (که خودش هم منطقاً درست است، چون واقعاً «چیزی مرتبط با این
    /// نقش» تغییر کرده)، این UPDATE را فعال می‌کند.
    /// </remarks>
    public void MarkPermissionsChanged()
    {
        UpdatedAt = DateTime.UtcNow;
    }
}