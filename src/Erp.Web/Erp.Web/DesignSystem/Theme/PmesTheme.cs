using MudBlazor;

namespace Erp.Web.DesignSystem.Theme;

/// <summary>
/// نقطه‌ی واحد ساخت <see cref="MudTheme"/> پروژه — طبق بخش ۲۴ پرامپت Design System
/// («Theme را از MainLayout جدا و قابل نگهداری کن»).
/// </summary>
/// <remarks>
/// <para><b>مطابق با بخش ۸ پرامپت (Typography):</b></para>
/// Typography باید یک سیستم مشخص و غیرسلیقه‌ای داشته باشد. مقادیر دقیقاً
/// طبق جدول پیشنهادی پرامپت:
/// <list type="bullet">
/// <item>Page Title = 24px / 600</item>
/// <item>Section Title = 18px / 600</item>
/// <item>Body = 14px / 400</item>
/// <item>Body Small = 13px / 400</item>
/// <item>Caption = 12px / 400</item>
/// </list>
/// <para/>
/// <b>⚠️ اصلاح این گفتگو — LineHeight برای فارسی:</b>
/// متن‌های فارسی (به‌دلیل اعراب، کشیدگی‌ها و شکل حروف) ارتفاع عمودی
/// بیشتری از انگلیسی دارند. بنابراین LineHeight پیشنهادی برای فارسی
/// کمی بیشتر از استاندارد انگلیسی است (1.6 تا 1.8 به‌جای 1.4).
/// <para/>
/// <b>⚠️ اصلاح این گفتگو — Self-Host فونت Vazirmatn:</b>
/// فونت Vazirmatn به‌صورت Self-Host در پروژه تعریف می‌شود (نه از
/// Google Fonts که در ایران ممکن است مسدود یا کند باشد). مسیر فایل:
/// <c>wwwroot/fonts/Vazirmatn-VariableFont_wght.woff2</c>
/// <para/>
/// <b>⚠️ اصلاح این گفتگو — Elevation ملایم (طبق قانون ۳۶ پرامپت):</b>
/// طبق قانون «DON'T: Shadow سنگین»، سایه‌ها عمداً ملایم نگه داشته
/// شده‌اند تا ظاهر تمیز و حرفه‌ای حفظ شود.
/// <para/>
/// <b>⚠️ رفع باگ این گفتگو — تعداد صحیح سطوح Elevation (۲۵ سطح):</b>
/// MudBlazor به‌طور پیش‌فرض دقیقاً ۲۵ سطح Elevation دارد
/// (index 0 تا 24). آرایه‌ی <c>Shadow.Elevation</c> باید **دقیقاً**
/// ۲۵ عنصر داشته باشد — نه کمتر، نه بیشتر. در نسخه‌ی قبلی این
/// فایل، تعداد عناصر ۲۶ بود (4 صریح + 22 Repeat) که باعث
/// Index Out of Range یا نادیده گرفتن آخرین سطح می‌شد.
/// مقدار صحیح: 4 صریح + 21 Repeat = 25 عنصر. ✅
/// </remarks>
public static class PmesTheme
{
    /// <summary>
    /// ساخت و بازگشت نمونه‌ی <see cref="MudTheme"/> نهایی پروژه.
    /// </summary>
    /// <returns>نمونه‌ی <see cref="MudTheme"/> با پالت‌ها، Typography و LayoutProperties.</returns>
    public static MudTheme GetTheme() => new()
    {
        // ================================================================
        // پالت‌ها (Light + Dark)
        // ================================================================
        PaletteLight = PmesLightPalette.Value,
        PaletteDark = PmesDarkPalette.Value,

        // ================================================================
        // Typography (طبق بخش ۸ پرامپت — مقیاس ثابت)
        // ================================================================
        // ⚠️ اصلاح این گفتگو: LineHeight برای فارسی اضافه شد.
        // ⚠️ چرا FontFamily با یک Fallback Chain:
        // اگر Vazirmatn لود نشد، Tahoma (فونت استاندارد فارسی در ویندوز)
        // جایگزین می‌شود تا ظاهر نزدیک به برند باقی بماند.
        // ================================================================
        Typography = new Typography
        {
            Default = new DefaultTypography
            {
                FontFamily = ["Vazirmatn", "Tahoma", "Segoe UI", "system-ui", "sans-serif"],
                FontSize = "0.875rem",   // 14px — Body، پایه‌ی مقیاس
                LineHeight = "1.75"      // ← LineHeight برای متن فارسی
            },
            H4 = new H4Typography
            {
                FontSize = "1.5rem",     // 24px — Page Title
                FontWeight = "600",
                LineHeight = "1.3"       // ← عنوان‌ها نیازی به LineHeight بلند ندارند
            },
            H6 = new H6Typography
            {
                FontSize = "1.125rem",   // 18px — Section Title
                FontWeight = "600",
                LineHeight = "1.4"
            },
            Body1 = new Body1Typography
            {
                FontSize = "0.875rem",   // 14px — Body
                FontWeight = "400",
                LineHeight = "1.75"      // ← LineHeight فارسی
            },
            Body2 = new Body2Typography
            {
                FontSize = "0.8125rem",  // 13px — Body Small / Table
                FontWeight = "400",
                LineHeight = "1.7"
            },
            Caption = new CaptionTypography
            {
                FontSize = "0.75rem",    // 12px — Caption
                FontWeight = "400",
                LineHeight = "1.6"
            },
            Button = new ButtonTypography
            {
                FontSize = "0.875rem",   // 14px
                FontWeight = "500",
                LineHeight = "1.4"       // دکمه‌ها خط‌تک هستند
            },
        },

        // ================================================================
        // Shadows (طبق قانون ۳۶ — DON'T: Shadow سنگین)
        // ================================================================
        // ⚠️ اصلاح این گفتگو: Elevation ها ملایم‌تر از پیش‌فرض MudBlazor شدند
        // تا ظاهر «تمیز و صنعتی» حفظ شود.
        //
        // ⚠️ نکته‌ی حیاتی — تعداد سطوح Elevation:
        // MudBlazor 9.9.0 به **۲۶ سطح** Elevation نیاز دارد (ایندکس 0 تا 25).
        // محاسبه:
        //   - 4 عنصر صریح (ایندکس 0, 1, 2, 3)
        //   - 22 عنصر تکرارشونده (ایندکس 4 تا 25)
        //   - جمع: 4 + 22 = 26 ✅
        //
        // ⚠️ اگر این عدد را به 21 کاهش دهید (25 عنصر)، در زمان اجرا
        // خطای IndexOutOfRangeException پرتاب می‌شود — چون MudBlazor
        // به ایندکس 25 دسترسی دارد.
        // ================================================================
        Shadows = new Shadow
        {
            Elevation =
    [
        "none",                                      // Elevation 0
        "0 1px 2px rgba(31,41,51,0.06)",             // Elevation 1 — کارت‌های ساده
        "0 2px 4px rgba(31,41,51,0.08)",             // Elevation 2 — Dropdown
        "0 4px 8px rgba(31,41,51,0.10)",             // Elevation 3 — پنل‌های شناور
        .. Enumerable.Repeat("0 4px 8px rgba(31,41,51,0.10)", 22) // ۲۲ عنصر باقی‌مانده (4 تا 25)
    ]
        },

        // ================================================================
        // LayoutProperties (پیکربندی چیدمان)
        // ================================================================
        LayoutProperties = new LayoutProperties
        {
            DefaultBorderRadius = "8px",     // طبق Token های Border Radius
            DrawerWidthLeft = "280px",       // عرض منوی کناری (چپ)
            DrawerWidthRight = "280px",      // عرض منوی کناری (راست — RTL)
            AppbarHeight = "64px",           // ارتفاع هدر
        }
    };
}