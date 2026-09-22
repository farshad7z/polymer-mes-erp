using Erp.Domain.Entities.Core;
using Microsoft.EntityFrameworkCore;
using Erp.Shared.Constants;

namespace Erp.Infrastructure.Persistence.Seed;

/// <summary>
/// مسئول Seed کردن Permissionهای پایه‌ای و غیرقابل‌حذف ماژول هسته (Core) و لایسنسینگ
/// — مطابق با سند ۲ (بخش ۸، مرحله ۹) و سند ۱۴ (مجوزهای لایسنس).
/// </summary>
/// <remarks>
/// <para><b>ارزش معماری (Architectural Value):</b></para>
/// این Seeder، پایه‌ی سیستم <b>Authorization مبتنی بر Permission</b> را پی‌ریزی می‌کند.
/// Permissionهای تعریف‌شده در اینجا، سنگ‌بنای کنترل دسترسی در کل پلتفرم هستند و
/// مستقیماً در سیاست‌های <see cref="Microsoft.AspNetCore.Authorization.AuthorizeAttribute"/>
/// و <see cref="Erp.Application.Common.Behaviors.LicenseEnforcementBehavior{TRequest,TResponse}"/>
/// مورد استفاده قرار می‌گیرند.
/// <para/>
/// <b>چرا از کلاس <see cref="Permissions"/> استفاده شده است؟</b>
/// <list type="bullet">
/// <item>برای جلوگیری از <b>رشته‌های جادویی (Magic Strings)</b> که منبع خطاهای
/// انسانی (مانند اشتباه تایپی) هستند.</item>
/// <item>برای بهره‌مندی از <b>IntelliSense</b> و <b>Type-Safety</b> در زمان کامپایل.</item>
/// <item>برای امکان <b>Refactoring امن</b> — با تغییر نام یک Permission در کلاس
/// <see cref="Permissions"/>، تمام ارجاعات در کل پروژه (از جمله Seederها و
/// <c>[Authorize]</c> Attributes) به‌طور خودکار به‌روزرسانی می‌شوند.</item>
/// <item>برای ایجاد یک <b>منبع واحد حقیقت (Single Source of Truth)</b> که در آن
/// تمام Permissionهای سیستم در یک مکان مرکزی قابل مشاهده و مدیریت هستند.</item>
/// </list>
/// <para/>
/// <b>چرا این Seeder جدا از <c>Program.cs</c> است؟</b>
/// <list type="bullet">
/// <item>برای رعایت اصل <b>تفکیک مسئولیت (Separation of Concerns)</b> و جلوگیری
/// از شلوغ‌شدن فایل Program.cs با جزئیات پیاده‌سازی.</item>
/// <item>با اضافه‌شدن هر ماژول جدید (Inventory, Production, Quality, ...)،
/// یک Seeder مجزا (مثلاً <see cref="InventoryPermissionSeeder"/>) در کنار این
/// کلاس ایجاد می‌شود که Permissionهای مختص آن ماژول را مدیریت می‌کند.</item>
/// <item>این رویکرد، کد را <b>قابل‌تست (Testable)</b> و <b>قابل‌نگهداری (Maintainable)</b>
/// نگه می‌دارد.</item>
/// </list>
/// <para/>
/// <b>ایمنی در برابر اجرای مجدد (Idempotency):</b>
/// این متد به‌گونه‌ای طراحی شده است که در هر بار اجرا (حتی اگر قبلاً اجرا شده باشد)
/// بدون خطا و بدون ایجاد رکورد تکراری، کار کند. این ویژگی حیاتی است، زیرا این Seeder
/// در زمان <b>Startup</b> برنامه (در محیط Development) یا در زمان <b>Migration</b>
/// اولیه اجرا می‌شود و نباید باعث بروز خطا یا ایجاد داده‌ی تکراری شود.
/// </remarks>
public static class CorePermissionSeeder
{
    /// <summary>
    /// لیست Permissionهای موردنیاز ماژول هسته (Core) و لایسنسینگ (Licensing).
    /// </summary>
    /// <remarks>
    /// <para><b>الگوی نام‌گذاری (Naming Convention):</b></para>
    /// تمام Permissionها از الگوی <c>{Module}.{Entity}.{Action}</c> پیروی می‌کنند.
    /// برای مثال:
    /// <list type="bullet">
    /// <item><c>Core.User.Manage</c> → دسترسی کامل مدیریتی روی کاربران.</item>
    /// <item><c>Licensing.Grant.Apply</c> → اجازه‌ی بارگذاری فایل لایسنس جدید.</item>
    /// </list>
    /// این الگو، جستجو و گروه‌بندی Permissionها در رابط‌های کاربری (مانند پنل مدیریت نقش‌ها) را آسان می‌کند.
    /// <para/>
    /// <b>چرا فقط یک Permission برای «Manage» کل موجودیت تعریف شده است؟</b>
    /// در فاز فعلی پروژه (ماژول هسته)، عملیات مختلف روی یک موجودیت (مانند Create, Update, Delete)
    /// با یک Permission کلی (Manage) پوشش داده شده‌اند. این تصمیم بر اساس اصل <b>KISS</b>
    /// (Keep It Simple, Stupid) گرفته شده است تا در ابتدای کار، پیچیدگی مدیریت دسترسی‌ها
    /// کاهش یابد. در صورت نیاز در آینده (مثلاً زمانی که نقش‌های مختلف با سطوح دسترسی
    /// متفاوت تعریف شوند)، می‌توان این Permissionها را به‌راحتی به View/Create/Edit/Delete
    /// تفکیک کرد (با یک Migration جدید و به‌روزرسانی همین Seeder).
    /// </remarks>
    private static readonly (string Code, string Module, string Description)[] CorePermissions =
    [
        // --- ماژول هسته (Core) ---
        (Permissions.Core.User_Manage, "Core", "مدیریت کامل کاربران (ساخت، ویرایش، غیرفعال‌سازی و مشاهده)"),
        (Permissions.Core.Role_Manage, "Core", "مدیریت نقش‌ها و تخصیص Permission به آن‌ها"),
        (Permissions.Core.ResourceAccess_Manage, "Core", "اعطا/لغو دسترسی کاربران به منابع محدودشده (انبار، تجهیز، ...)"),

        // --- ماژول لایسنسینگ (Licensing) — طبق سند ۱۴ ---
        (Permissions.Licensing.Installation_View, "Licensing", "مشاهده اطلاعات نصب (Installation ID) برای ارسال به پشتیبانی"),
        (Permissions.Licensing.Grant_Apply, "Licensing", "بارگذاری فایل لایسنس جدید برای ارتقاء یا تمدید اشتراک"),
        (Permissions.Licensing.Grant_View, "Licensing", "مشاهده تاریخچه‌ی لایسنس‌های اعمال‌شده و وضعیت فعلی"),
    ];

    /// <summary>
    /// عملیات اصلی Seed کردن Permissionها در دیتابیس.
    /// </summary>
    /// <param name="dbContext">کانتکست دیتابیس (لایه‌ی Infrastructure).</param>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <remarks>
    /// <para><b>جریان اجرا (Flow):</b></para>
    /// <list type="number">
    /// <item>برای هر Permission در لیست <see cref="CorePermissions"/></item>
    /// <item>بررسی می‌کند که آیا قبلاً در دیتابیس وجود دارد یا خیر (بر اساس <c>Code</c>).</item>
    /// <item>اگر وجود نداشت، یک رکورد جدید از نوع <see cref="Permission"/> می‌سازد.</item>
    /// <item>در پایان، تمام تغییرات را یک‌جا ذخیره می‌کند (<see cref="DbContext.SaveChangesAsync"/>).</item>
    /// </list>
    /// <para/>
    /// <b>نکته‌ی امنیتی:</b>
    /// این متد فقط مجوز ایجاد Permissionهای جدید را دارد و هرگز Permissionهای موجود
    /// را ویرایش یا حذف نمی‌کند. این طراحی از تغییرات ناخواسته در ساختار امنیتی سیستم
    /// جلوگیری می‌کند.
    /// <para/>
    /// <b>بهینه‌سازی عملکرد:</b>
    /// به‌جای افزودن هر Permission به‌صورت تکی (که باعث رفت‌وآمدهای متعدد به دیتابیس
    /// در حین <c>SaveChanges</c> می‌شود)، ابتدا تمام Permissionهای جدید را در یک
    /// لیست جمع‌آوری کرده و سپس با یک فراخوانی <c>AddRangeAsync</c> و یک بار
    /// <c>SaveChangesAsync</c> آن‌ها را ذخیره می‌کند. این کار به‌ویژه در زمان
    /// اجرای اولیه‌ی برنامه (که ممکن است چندین Seeder پشت‌سر هم اجرا شوند) تأثیر
    /// قابل‌توجهی بر کارایی دارد.
    /// </remarks>
    public static async Task SeedAsync(ErpDbContext dbContext, CancellationToken cancellationToken = default)
    {
        try
        {
            var permissionsToAdd = new List<Permission>();

            foreach (var (code, module, description) in CorePermissions)
            {
                var exists = await dbContext.Permissions.AnyAsync(p => p.Code == code, cancellationToken);
                if (!exists)
                {
                    var permission = Permission.Create(code, module, description);
                    permissionsToAdd.Add(permission);
                }
            }

            // اگر Permission جدیدی برای افزودن وجود داشت، آن‌ها را یک‌جا اضافه و ذخیره می‌کنیم
            if (permissionsToAdd.Count != 0)
            {
                await dbContext.Permissions.AddRangeAsync(permissionsToAdd, cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
            }
        }
        catch (DbUpdateException dbEx)
        {
            // خطای مربوط به دیتابیس (مانند نقض Unique Constraint)
            // لاگ خطا با استفاده از Console یا سیستم لاگ
            Console.WriteLine($"خطای دیتابیس در Seed کردن Permissionها: {dbEx.Message}");
            if (dbEx.InnerException != null)
                Console.WriteLine($"جزئیات بیشتر: {dbEx.InnerException.Message}");

            // پرتاب مجدد خطا برای اینکه لایه‌ی بالاتر از وقوع خطا مطلع شود
            throw;
        }
       catch (Exception ex)
        {
            // سایر خطاها (مانند مشکل در ایجاد Permission)
            Console.WriteLine($"خطای غیرمنتظره در Seed کردن Permissionها: {ex.Message}");
            throw;
        }
    }
}