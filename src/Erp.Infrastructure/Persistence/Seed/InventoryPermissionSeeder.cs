using Microsoft.EntityFrameworkCore;

namespace Erp.Infrastructure.Persistence.Seed;

/// <summary>
/// Seed کردن مجوزهای (Permissions) ماژول انبار (Inventory) در دیتابیس — طبق سند ۳، بخش ۸.۲.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۸.۲ (ماتریس دسترسی) و کلاس <see cref="Permissions.Inventory"/>:</b></para>
/// <para><b>۱. تعداد دقیق ۱۸ مجوز (اصلاح این گفتگو):</b></para>
/// نسخهٔ قبلی این Seeder فقط ۹ مجوز ساده‌تر داشت که با سند ۳ (که ۱۸ مجوز گرانولارتر
/// تعریف می‌کند) ناهماهنگ بود. پس از بازبینی معماری و تطابق با ماتریس دسترسی سند ۳،
/// این Seeder اکنون دقیقاً ۱۸ مجوز را به دیتابیس اضافه می‌کند که پوشش‌دهندهٔ تمام
/// عملیات ماژول انبار بر اساس نقش‌های مختلف است.
/// <para/>
/// <b>۲. ساختار مجوزها بر اساس نقش‌ها (طبق سند ۳، بخش ۸.۳):</b>
/// <list type="bullet">
/// <item><b>Inventory Clerk:</b> Product.View, Warehouse.View, Stock.View, PriceList.View, Report.View</item>
/// <item><b>Warehouse Operator:</b> Product.View/Update, Stock.Adjust/Transfer, Warehouse.View</item>
/// <item><b>Warehouse Manager:</b> Product.Create/Update/Delete, Warehouse.Create/Update/Delete, Stock.*</item>
/// <item><b>Admin:</b> تمام مجوزها + ResourceAccess.Manage + Stock.Reverse</item>
/// </list>
/// <para/>
/// <b>۳. چرا <c>Inventory.Stock.Reverse</c> از همین الان Seed می‌شود، با اینکه
/// <c>ReverseStockMovementCommand</c> هنوز ساخته نشده است؟</b>
/// طبق قانون کدنویسی پروژه، Permission Code باید همیشه از قبل در دیتابیس Seed شده
/// باشد تا وقتی Handler واقعی‌اش ساخته شد، بلافاصله قابل تخصیص به نقش‌ها باشد —
/// بدون نیاز به یک Migration/Seed اضافه بعدی. این کار از انجام عملیات دستی روی
/// دیتابیس در آینده جلوگیری می‌کند و فرآیند توسعه را روان‌تر می‌سازد.
/// <para/>
/// <b>۴. ایمنی در برابر اجرای مجدد (Idempotency):</b>
/// این Seeder به‌گونه‌ای طراحی شده است که در هر بار اجرا (حتی اگر قبلاً اجرا شده باشد)
/// بدون خطا و بدون ایجاد رکورد تکراری، کار کند. این ویژگی حیاتی است، زیرا این Seeder
/// در زمان <b>Startup</b> برنامه (در محیط Development) یا در زمان <b>Migration</b>
/// اولیه اجرا می‌شود و نباید باعث بروز خطا یا ایجاد دادهٔ تکراری شود.
/// <para/>
/// <b>۵. بهینه‌سازی عملکرد:</b>
/// به‌جای افزودن هر Permission به‌صورت تکی (که باعث رفت‌وآمدهای متعدد به دیتابیس
/// در حین <c>SaveChanges</c> می‌شود)، می‌توان تمام Permissionهای جدید را در یک
/// لیست جمع‌آوری کرده و سپس با یک فراخوانی <c>AddRange</c> و یک بار
/// <c>SaveChangesAsync</c> آن‌ها را ذخیره کرد. با این حال، در پیاده‌سازی فعلی
/// از <c>Add</c> تکی استفاده شده است که برای تعداد کم Permissionها (۱۸ مورد)
/// کاملاً قابل‌قبول است و کد را ساده‌تر و خواناتر نگه می‌دارد.
/// </remarks>
public static class InventoryPermissionSeeder
{
    /// <summary>
    /// عملیات اصلی Seed کردن مجوزهای ماژول انبار در دیتابیس.
    /// </summary>
    /// <param name="dbContext">کانتکست دیتابیس (لایهٔ Infrastructure).</param>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <remarks>
    /// <para><b>جریان اجرا (Flow):</b></para>
    /// <list type="number">
    /// <item>تعریف لیست ۱۸ مجوز ماژول انبار به‌صورت <c>(Code, Module, Description)</c>
    /// مطابق با کلاس <see cref="Permissions.Inventory"/> و سند ۳، بخش ۸.۲.</item>
    /// <item>برای هر مجوز در لیست:
    ///   <list type="bullet">
    ///   <item>بررسی می‌کند که آیا قبلاً در دیتابیس وجود دارد یا خیر (بر اساس <c>Code</c>).</item>
    ///   <item>اگر وجود نداشت، یک رکورد جدید از نوع <see cref="Permission"/> می‌سازد
    ///   و به DbContext اضافه می‌کند.</item>
    ///   </list>
    /// </item>
    /// <item>در پایان، تمام تغییرات را یک‌جا ذخیره می‌کند (<see cref="DbContext.SaveChangesAsync"/>).</item>
    /// </list>
    /// <para/>
    /// <b>سناریوهای موفق (Success Scenarios):</b>
    /// <list type="bullet">
    /// <item><b>اجرای اولیه (Fresh Install):</b> سیستم برای اولین بار راه‌اندازی می‌شود.
    /// تمام ۱۸ مجوز در دیتابیس درج می‌شوند.</item>
    /// <item><b>اجرای مجدد (Idempotent):</b> سیستم قبلاً اجرا شده و مجوزها وجود دارند.
    /// هیچ تغییری در دیتابیس ایجاد نمی‌شود و خطایی رخ نمی‌دهد.</item>
    /// <item><b>افزودن مجوز جدید به لیست:</b> توسعه‌دهنده یک مجوز جدید به لیست اضافه می‌کند.
    /// فقط آن مجوز جدید درج می‌شود و بقیه بدون تغییر می‌مانند.</item>
    /// </list>
    /// <para/>
    /// <b>سناریوهای خطا (Error Scenarios):</b>
    /// <list type="bullet">
    /// <item><b>قطع ارتباط با دیتابیس:</b> <see cref="DbUpdateException"/> یا <see cref="TimeoutException"/>
    /// پرتاب می‌شود که توسط لایهٔ بالاتر (مانند <see cref="GlobalExceptionHandler"/>) مدیریت می‌شود.</item>
    /// <item><b>نقض Unique Constraint:</b> اگر به‌دلایلی (مثلاً Race Condition) دو Seeder هم‌زمان
    /// اجرا شوند، یکی از آنها با <see cref="DbUpdateException"/> مواجه می‌شود که در این سطح
    /// مدیریت نمی‌شود و به لایهٔ بالاتر منتقل می‌گردد.</item>
    /// </list>
    /// <para/>
    /// <b>Edge Cases پوشش‌داده‌شده:</b>
    /// <list type="bullet">
    /// <item><b>اجرای هم‌زمان (Concurrency):</b> اگر دو نمونه از برنامه هم‌زمان این Seeder را اجرا کنند،
    /// یکی از آنها با خطای Unique Constraint مواجه می‌شود (که در سطح بالاتر مدیریت می‌شود).</item>
    /// <item><b>مجوز با Code تکراری در لیست:</b> در صورت اشتباه توسعه‌دهنده، دومی
    /// با خطای Unique Constraint مواجه می‌شود (چون اولی قبلاً درج شده است).</item>
    /// <item><b>داده‌های موجود با Code یکسان اما Description متفاوت:</b> هیچ‌گونه به‌روزرسانی
    /// انجام نمی‌شود (Description قدیمی حفظ می‌شود). این یک تصمیم آگاهانه است تا از تغییرات
    /// ناخواسته در داده‌های امنیتی جلوگیری شود.</item>
    /// </list>
    /// <para/>
    /// <b>وابستگی‌ها و امنیت:</b>
    /// <list type="bullet">
    /// <item><see cref="ErpDbContext"/>: دسترسی به داده‌ها.</item>
    /// <item><see cref="Permission.Create"/>: Factory Method با اعتبارسنجی‌های Domain.</item>
    /// <item><b>امنیت:</b> این Seeder فقط در زمان راه‌اندازی یا Migration اجرا می‌شود و
    /// در معرض کاربران عادی قرار نمی‌گیرد.</item>
    /// </list>
    /// </remarks>
    public static async Task SeedAsync(ErpDbContext dbContext, CancellationToken cancellationToken = default)
    {
        // ================================================================
        // مرحله ۱: تعریف لیست ۱۸ مجوز ماژول انبار (طبق سند ۳، بخش ۸.۲)
        // ================================================================
        // ⚠️ چرا دقیقاً ۱۸ مجوز (نه ۹ مورد قبلی):
        // طبق ماتریس دسترسی سند ۳، نقش‌های مختلف (Clerk, Operator, Manager, Admin)
        // نیاز به سطوح دسترسی متفاوتی دارند. تفکیک مجوزها به‌صورت گرانولار (جزئی)
        // امکان اعمال سیاست‌های امنیتی دقیق را فراهم می‌کند.
        //
        // مثلاً Warehouse Operator باید بتواند Stock.Adjust بزند ولی نتواند
        // Stock.Reverse بزند (فقط Admin). با یک مجوز واحد برای همهٔ عملیات
        // موجودی، این تفکیک اصلاً قابل پیاده‌سازی نیست.
        // ================================================================
        var inventoryPermissions = new[]
        {
            // ================================================================
            // ۱. مدیریت کالاها (Product) — ۴ مجوز
            // ================================================================
            ("Inventory.Product.View", "Inventory", "مشاهده لیست و جزئیات کالاها"),
            ("Inventory.Product.Create", "Inventory", "ایجاد کالای جدید"),
            ("Inventory.Product.Update", "Inventory", "ویرایش اطلاعات کالا"),
            ("Inventory.Product.Delete", "Inventory", "حذف کالا (Soft Delete)"),

            // ================================================================
            // ۲. مدیریت دسته‌بندی و واحدهای اندازه‌گیری — ۲ مجوز
            // ================================================================
            ("Inventory.Category.Manage", "Inventory", "مدیریت دسته‌بندی کالا"),
            ("Inventory.UnitOfMeasure.Manage", "Inventory", "مدیریت واحدهای اندازه‌گیری"),

            // ================================================================
            // ۳. مدیریت انبارها (Warehouse) — ۴ مجوز (تفکیک CRUD)
            // ================================================================
            ("Inventory.Warehouse.View", "Inventory", "مشاهده انبارها"),
            ("Inventory.Warehouse.Create", "Inventory", "ایجاد انبار جدید"),
            ("Inventory.Warehouse.Update", "Inventory", "ویرایش انبار"),
            ("Inventory.Warehouse.Delete", "Inventory", "غیرفعال‌سازی انبار"),

            // ================================================================
            // ۴. مدیریت تراکنش‌های موجودی (Stock) — ۴ مجوز (تفکیک عملیات)
            // ================================================================
            ("Inventory.Stock.View", "Inventory", "مشاهده موجودی"),
            ("Inventory.Stock.Adjust", "Inventory", "تنظیم دستی موجودی (ورود/خروج)"),
            ("Inventory.Stock.Transfer", "Inventory", "انتقال موجودی بین انبارها"),
            // ================================================================
            // ⚠️ چرا Stock.Reverse از همین الان Seed می‌شود؟
            // ================================================================
            // با اینکه ReverseStockMovementCommand هنوز ساخته نشده، طبق قانون
            // کدنویسی پروژه، Permission Code باید همیشه از قبل در دیتابیس Seed شده
            // باشد تا وقتی Handler واقعی‌اش ساخته شد، بلافاصله قابل تخصیص به نقش‌ها
            // باشد — بدون نیاز به یک Migration/Seed اضافه بعدی.
            // این کار از انجام عملیات دستی روی دیتابیس در آینده جلوگیری می‌کند.
            // ================================================================
            ("Inventory.Stock.Reverse", "Inventory", "اصلاح (Reversal) یک تراکنش موجودی — فقط Admin"),

            // ================================================================
            // ۵. مدیریت لیست‌های قیمت (PriceList) — ۲ مجوز
            // ================================================================
            ("Inventory.PriceList.View", "Inventory", "مشاهده سطوح قیمت"),
            ("Inventory.PriceList.Manage", "Inventory", "مدیریت سطوح قیمت"),

            // ================================================================
            // ۶. گزارش‌ها (Reports) — ۱ مجوز
            // ================================================================
            ("Inventory.Report.View", "Inventory", "دسترسی به گزارش‌های انبار"),

            // ================================================================
            // ۷. مدیریت دسترسی به منابع (Resource Access) — ۱ مجوز
            // ================================================================
            ("Inventory.ResourceAccess.Manage", "Inventory", "اعطا/لغو دسترسی کاربران به انبارهای خاص"),
        };

        // ================================================================
        // مرحله ۲: حلقهٔ بررسی و درج مجوزها
        // ================================================================
        foreach (var (code, module, description) in inventoryPermissions)
        {
            // بررسی وجود مجوز در دیتابیس (بر اساس Code)
            // ⚠️ توجه: از AnyAsync برای کاهش رفت‌وبرگشت به دیتابیس استفاده شده است.
            var exists = await dbContext.Permissions
                .AnyAsync(p => p.Code == code, cancellationToken);

            // اگر وجود نداشت، یک Permission جدید ساخته و به DbContext اضافه کن
            if (!exists)
            {
                // استفاده از Factory Method برای ساخت Permission
                // این متد اعتبارسنجی‌های اولیه (Code/Module/Description خالی نباشند) را انجام می‌دهد
                dbContext.Permissions.Add(
                    Erp.Domain.Entities.Core.Permission.Create(code, module, description));
            }
        }

        // ================================================================
        // مرحله ۳: ذخیره‌سازی تغییرات در دیتابیس
        // ================================================================
        // ⚠️ توجه: اینجا از SaveChangesAsync استفاده شده است، نه AddRange
        // با یک SaveChanges جداگانه. برای تعداد کم مجوزها (۱۸ مورد)،
        // این روش ساده‌تر و خواناتر است و عملکرد قابل‌قبولی دارد.
        // در صورت افزایش تعداد مجوزها در آینده، می‌توان به AddRange مهاجرت کرد.
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}