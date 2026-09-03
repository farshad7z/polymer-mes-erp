namespace Erp.Shared.Constants;

/// <summary>
/// مرجع متمرکز و Type-Safe برای تمام Permissionهای سیستم.
/// </summary>
/// <remarks>
/// <para>
/// <b>مطابق با سند ۲، بخش ۸ (مدیریت Permissionها) و سند ۳ (ماژول انبار):</b>
/// </para>
/// <para>
/// <b>۱. ساختار سلسله‌مراتبی (Hierarchical Structure):</b>
/// هر ماژول (Core, Licensing, Inventory, ...) به‌عنوان یک کلاس تو در تو (Nested Class)
/// تعریف شده است تا دسترسی به Permissionها به‌صورت <c>Permissions.Core.User_Manage</c>
/// باشد و IDE بتواند تمام گزینه‌ها را از طریق IntelliSense پیشنهاد دهد.
/// این ساختار همچنین امکان گروه‌بندی منطقی مجوزها را فراهم می‌کند و از پراکندگی
/// رشته‌های جادویی (Magic Strings) در سراسر پروژه جلوگیری می‌نماید.
/// </para>
/// <para>
/// <b>۲. الگوی نام‌گذاری (Naming Convention):</b>
/// تمام مجوزها از الگوی <c>{Module}.{Entity}.{Action}</c> پیروی می‌کنند:
/// <list type="bullet">
/// <item><b>Module</b>: نام ماژول (مانند Core، Licensing، Inventory، Production)</item>
/// <item><b>Entity</b>: نام موجودیت یا حوزه (مانند User، Role، Product، Warehouse)</item>
/// <item><b>Action</b>: نوع دسترسی (مانند Manage، Create، Edit، Delete، View)</item>
/// </list>
/// این الگو یکپارچگی، قابلیت جستجو و مدیریت آسان مجوزها را در سراسر سیستم
/// تضمین می‌کند. همچنین امکان اعمال سیاست‌های امنیتی بر اساس الگو (مثلاً
/// همه مجوزهای شروع‌شونده با "Inventory.") را فراهم می‌سازد.
/// </para>
/// <para>
/// <b>۳. دلیل استفاده از <see cref="string"/> به‌صورت <c>const</c>:</b>
/// <list type="bullet">
/// <item><b>Type-Safe بودن:</b> استفاده از ثابت‌های رشته‌ای به‌جای رشته‌های
/// لفظی (Literal Strings) از بروز خطاهای تایپی در زمان کامپایل جلوگیری می‌کند.</item>
/// <item><b>Refactoring امن:</b> تغییر نام یک Permission با F2 در IDE، تمام
/// ارجاعات آن را در کل پروژه (از جمله <see cref="AuthorizeAttribute"/>ها،
/// Seederها و منطق Business) به‌روزرسانی می‌کند.</item>
/// <item><b>Single Source of Truth:</b> تمام مجوزها در یک مکان متمرکز تعریف
/// شده‌اند و نیازی به کپی‌کردن رشته‌ها در فایل‌های مختلف نیست.</item>
/// <item><b>Performance:</b> ثابت‌های رشته‌ای در زمان کامپایل به‌صورت
/// <c>Literal</c> در IL قرار می‌گیرند و هیچ هزینه‌ی اجرایی ندارند.</item>
/// </list>
/// </para>
/// <para>
/// <b>۴. دیکشنری <see cref="Descriptions"/>:</b>
/// این دیکشنری‌ها برای استفاده در لایه‌های UI (برای نمایش نام خوانا به کاربر)
/// و گزارش‌ها (برای مستندسازی دسترسی‌ها) طراحی شده‌اند. هر مجوز یک توضیح مختصر
/// دارد که هدف و محدودهٔ دسترسی آن را مشخص می‌کند.
/// <para/>
/// <b>مزایا:</b>
/// <list type="bullet">
/// <item>امکان نمایش نام فارسی/انگلیسی مجوزها در پنل مدیریت نقش‌ها</item>
/// <item>استفاده در گزارش‌های حسابرسی (Audit Logs) برای ثبت عملیات انجام‌شده</item>
/// <item>امکان تولید خودکار مستندات امنیتی سیستم</item>
/// </list>
/// </para>
/// <para>
/// <b>۵. هماهنگی با Seederها (مانند <see cref="InventoryPermissionSeeder"/>):</b>
/// مقادیر تعریف‌شده در این کلاس مستقیماً در Seederها (مانند <see cref="CorePermissionSeeder"/>
/// و <see cref="InventoryPermissionSeeder"/>) و همچنین در <see cref="AuthorizeAttribute"/>
/// استفاده می‌شوند. این هماهنگی تضمین می‌کند که:
/// <list type="bullet">
/// <item>مجوزهای تعریف‌شده در کد، با مجوزهای ذخیره‌شده در دیتابیس مطابقت دارند.</item>
/// <item>هرگونه تغییر در نام مجوزها به‌طور خودکار در تمام لایه‌ها منعکس می‌شود.</item>
/// <item>از بروز خطاهای «Permission not found» در زمان اجرا جلوگیری می‌شود.</item>
/// </list>
/// </para>
/// <para>
/// <b>۶. توسعه‌پذیری (Extensibility):</b>
/// با اضافه‌شدن ماژول‌های جدید (مانند Production، Quality، HR)، یک کلاس
/// تو در تو جدید به همین الگو اضافه می‌شود. این رویکرد از تغییرات در ماژول‌های
/// موجود جلوگیری می‌کند و اصل <b>Open/Closed Principle (OCP)</b> را رعایت می‌نماید.
/// </para>
/// </remarks>
public static class Permissions
{
    /// <summary>
    /// ماژول هسته (Core) — شامل مدیریت کاربران، نقش‌ها و دسترسی سطح منبع.
    /// </summary>
    /// <remarks>
    /// این مجوزها پایه‌ترین سطح دسترسی در سیستم هستند و معمولاً به ادمین‌های
    /// سیستم یا کاربران با بالاترین سطح دسترسی اختصاص می‌یابند.
    /// </remarks>
    public static class Core
    {
        /// <summary>مدیریت کامل کاربران (ساخت، ویرایش، غیرفعال‌سازی و مشاهده).</summary>
        public const string User_Manage = "Core.User.Manage";

        /// <summary>مدیریت نقش‌ها و تخصیص Permission به آن‌ها.</summary>
        public const string Role_Manage = "Core.Role.Manage";

        /// <summary>اعطا/لغو دسترسی کاربران به منابع محدودشده (انبار، تجهیز، ...).</summary>
        public const string ResourceAccess_Manage = "Core.ResourceAccess.Manage";

        /// <summary>
        /// توضیحات مجوزهای ماژول Core.
        /// </summary>
        /// <remarks>
        /// این دیکشنری در پنل مدیریت نقش‌ها برای نمایش نام خوانا به کاربران
        /// و در گزارش‌های حسابرسی برای ثبت جزئیات عملیات استفاده می‌شود.
        /// </remarks>
        public static readonly Dictionary<string, string> Descriptions = new()
        {
            [User_Manage] = "مدیریت کامل کاربران (ساخت، ویرایش، غیرفعال‌سازی)",
            [Role_Manage] = "مدیریت نقش‌ها و تخصیص Permission به آن‌ها",
            [ResourceAccess_Manage] = "اعطا/لغو دسترسی کاربران به منابع محدودشده"
        };
    }

    /// <summary>
    /// ماژول لایسنسینگ (Licensing) — شامل مشاهده نصب، اعمال و تاریخچهٔ لایسنس.
    /// </summary>
    /// <remarks>
    /// این مجوزها برای مدیریت چرخه‌ی حیات لایسنس‌ها و نصب‌های سیستم طراحی شده‌اند.
    /// معمولاً فقط کاربران با نقش ادمین سازمانی یا پشتیبانی فنی به این مجوزها دسترسی دارند.
    /// </remarks>
    public static class Licensing
    {
        /// <summary>مشاهده اطلاعات نصب (Installation ID) برای ارسال به پشتیبانی.</summary>
        public const string Installation_View = "Licensing.Installation.View";

        /// <summary>بارگذاری فایل لایسنس جدید برای ارتقاء یا تمدید اشتراک.</summary>
        public const string Grant_Apply = "Licensing.Grant.Apply";

        /// <summary>مشاهده تاریخچهٔ لایسنس‌های اعمال‌شده و وضعیت فعلی.</summary>
        public const string Grant_View = "Licensing.Grant.View";

        /// <summary>
        /// توضیحات مجوزهای ماژول Licensing.
        /// </summary>
        public static readonly Dictionary<string, string> Descriptions = new()
        {
            [Installation_View] = "مشاهده اطلاعات نصب (Installation ID)",
            [Grant_Apply] = "بارگذاری فایل لایسنس جدید",
            [Grant_View] = "مشاهده تاریخچه لایسنس‌های اعمال‌شده"
        };
    }


/// <summary>
/// مجوزهای (Permissions) ماژول انبار (Inventory) — طبق سند ۳، بخش ۸.۲ (ماتریس دسترسی).
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۸.۲ و ۸.۳ (ماتریس دسترسی نقش‌ها):</b></para>
/// <para><b>۱. چرا این مجوزها به‌صورت گرانولار (جزئی) تعریف شده‌اند؟</b></para>
/// نسخهٔ قبلی این کلاس فقط ۹ کد ساده‌تر داشت (مانند <c>Product.Create</c>، <c>Warehouse.Manage</c>،
/// <c>StockTransaction.Create</c>) که با سند ۳ (که ۱۸ کد گرانولارتر تعریف می‌کند) ناهماهنگ بود.
/// این ناهماهنگی صرفاً یک تفاوت اسمی نیست — طبق ماتریس دسترسی سند ۳ (بخش ۸.۳):
/// <list type="bullet">
/// <item><b>Warehouse Operator</b> باید بتواند <c>Stock.Adjust</c> بزند ولی نتواند
/// <c>Stock.Reverse</c> بزند (فقط Admin).</item>
/// <item><b>Warehouse Manager</b> باید بتواند <c>Warehouse.Create/Update/Delete</c> کند.</item>
/// <item><b>Inventory Clerk</b> فقط باید <c>Product.View</c> و <c>Stock.View</c> داشته باشد.</item>
/// </list>
/// با یک Permission واحد برای همهٔ عملیات موجودی، این تفکیک اصلاً قابل پیاده‌سازی نیست.
/// <para/>
/// <b>۲. ساختار نام‌گذاری (Naming Convention):</b>
/// تمام مجوزها از الگوی <c>Inventory.{Entity}.{Action}</c> پیروی می‌کنند:
/// <list type="bullet">
/// <item><b>Entity:</b> موجودیت یا حوزه (Product, Category, Warehouse, Stock, PriceList, Report, ResourceAccess)</item>
/// <item><b>Action:</b> نوع دسترسی (View, Create, Update, Delete, Manage, Adjust, Transfer, Reverse)</item>
/// </list>
/// این الگو امکان گروه‌بندی منطقی و اعمال سیاست‌های امنیتی بر اساس الگو را فراهم می‌کند.
/// <para/>
/// <b>۳. تفکیک مجوزهای موجودی (Stock) بر اساس عملیات:</b>
/// <list type="bullet">
/// <item><b>Stock.View:</b> مشاهده موجودی و تاریخچه تراکنش‌ها (همهٔ نقش‌ها).</item>
/// <item><b>Stock.Adjust:</b> تنظیم دستی موجودی (افزایش/کاهش) — برای Warehouse Operator.</item>
/// <item><b>Stock.Transfer:</b> انتقال موجودی بین انبارها — برای Warehouse Operator.</item>
/// <item><b>Stock.Reverse:</b> برگشت (Reversal) یک تراکنش اشتباه — فقط Admin.</item>
/// </list>
/// این تفکیک دقیقاً مطابق با ماتریس دسترسی سند ۳، بخش ۸.۳ است.
/// <para/>
/// <b>۴. تفکیک مجوزهای انبار (Warehouse) بر اساس عملیات CRUD:</b>
/// <list type="bullet">
/// <item><b>Warehouse.View:</b> مشاهده لیست و جزئیات انبارها.</item>
/// <item><b>Warehouse.Create:</b> ایجاد انبار جدید.</item>
/// <item><b>Warehouse.Update:</b> ویرایش اطلاعات انبار.</item>
/// <item><b>Warehouse.Delete:</b> حذف (غیرفعال‌سازی) انبار.</item>
/// </list>
/// این تفکیک امکان واگذاری دسترسی‌های مختلف به نقش‌های مختلف (مثلاً Manager vs Operator) را فراهم می‌کند.
/// <para/>
/// <b>۵. مجوزهای اضافی برای ماژول‌های آینده:</b>
/// <list type="bullet">
/// <item><b>PriceList.View/Manage:</b> برای مدیریت لیست‌های قیمت (سند ۳، بخش ۵).</item>
/// <item><b>Report.View:</b> برای مشاهده گزارش‌های انبار و موجودی.</item>
/// <item><b>ResourceAccess.Manage:</b> برای اعطا/لغو دسترسی کاربران به انبارهای خاص (سند ۲، بخش ۷).</item>
/// </list>
/// <para/>
/// <b>۶. هماهنگی با Seederها:</b>
/// این مجوزها در <see cref="InventoryPermissionSeeder"/> به دیتابیس اضافه می‌شوند.
/// هرگونه تغییر در این کلاس باید با Seeder مربوطه هماهنگ شود.
/// </remarks>
public static class Inventory
{
    // ================================================================
    // مدیریت کالاها (Product) — طبق سند ۳، بخش ۳
    // ================================================================

    /// <summary>
    /// مشاهده لیست و جزئیات کالاها — حداقل سطح دسترسی برای همهٔ کاربران انبار.
    /// </summary>
    public const string Product_View = "Inventory.Product.View";

    /// <summary>
    /// ایجاد کالای جدید — برای کاربرانی که مسئول ثبت کالاهای جدید هستند.
    /// </summary>
    public const string Product_Create = "Inventory.Product.Create";

    /// <summary>
    /// ویرایش اطلاعات کالا (نام، توضیحات، بارکد، حد موجودی و ...) — برای مدیران کالا.
    /// </summary>
    public const string Product_Update = "Inventory.Product.Update";

    /// <summary>
    /// حذف کالا (Soft Delete) — عملیات حساس که باید محدود به نقش‌های ارشد باشد.
    /// </summary>
    public const string Product_Delete = "Inventory.Product.Delete";

    // ================================================================
    // مدیریت دسته‌بندی کالاها و واحدهای اندازه‌گیری — سند ۳، بخش ۳
    // ================================================================

    /// <summary>
    /// مدیریت کامل دسته‌بندی کالاها (ایجاد، ویرایش، حذف) — معمولاً برای مدیران انبار.
    /// </summary>
    /// <remarks>
    /// برخلاف محصولات که عملیات CRUD جداگانه دارند، دسته‌بندی‌ها با یک مجوز
    /// «Manage» مدیریت می‌شوند زیرا تعداد تغییرات در دسته‌بندی‌ها کمتر است و
    /// نیاز به تفکیک دقیق‌تری ندارد.
    /// </remarks>
    public const string Category_Manage = "Inventory.Category.Manage";

    /// <summary>
    /// مدیریت کامل واحدهای اندازه‌گیری (ایجاد، ویرایش، حذف) — معمولاً برای مدیران انبار.
    /// </summary>
    /// <remarks>
    /// واحدهای اندازه‌گیری می‌توانند سراسری (Global) یا اختصاصی هر شرکت باشند.
    /// این مجوز به کاربر اجازه می‌دهد هر دو نوع را مدیریت کند.
    /// </remarks>
    public const string UnitOfMeasure_Manage = "Inventory.UnitOfMeasure.Manage";

    // ================================================================
    // مدیریت انبارها (Warehouse) — سند ۳، بخش ۳
    // ================================================================

    /// <summary>
    /// مشاهده لیست و جزئیات انبارها — برای کاربرانی که نیاز به دیدن انبارها دارند.
    /// </summary>
    public const string Warehouse_View = "Inventory.Warehouse.View";

    /// <summary>
    /// ایجاد انبار جدید — معمولاً برای مدیران ارشد یا ادمین‌های سیستم.
    /// </summary>
    public const string Warehouse_Create = "Inventory.Warehouse.Create";

    /// <summary>
    /// ویرایش اطلاعات انبار (نام، کد، آدرس، وضعیت پیش‌فرض) — برای مدیران انبار.
    /// </summary>
    public const string Warehouse_Update = "Inventory.Warehouse.Update";

    /// <summary>
    /// حذف (غیرفعال‌سازی) انبار — عملیات حساس که باید محدود به ادمین‌های سیستم باشد.
    /// </summary>
    public const string Warehouse_Delete = "Inventory.Warehouse.Delete";

    // ================================================================
    // مدیریت تراکنش‌های موجودی (Stock) — سند ۳، بخش ۷
    // ================================================================

    /// <summary>
    /// مشاهده موجودی و تاریخچه تراکنش‌ها — حداقل سطح دسترسی برای همهٔ کاربران انبار.
    /// </summary>
    public const string Stock_View = "Inventory.Stock.View";

    /// <summary>
    /// تنظیم دستی موجودی (افزایش/کاهش) — برای Warehouse Operator و مدیران.
    /// </summary>
    /// <remarks>
    /// این مجوز به کاربر اجازه می‌دهد موجودی را به‌صورت دستی افزایش یا کاهش دهد.
    /// عملیات با <see cref="MovementType.AdjustmentIn"/> یا <see cref="MovementType.AdjustmentOut"/>
    /// و <see cref="ReferenceType.Manual"/> ثبت می‌شود.
    /// </remarks>
    public const string Stock_Adjust = "Inventory.Stock.Adjust";

    /// <summary>
    /// انتقال موجودی بین انبارها — برای Warehouse Operator و مدیران.
    /// </summary>
    /// <remarks>
    /// این مجوز به کاربر اجازه می‌دهد کالا را از یک انبار به انبار دیگر منتقل کند.
    /// عملیات با <see cref="MovementType.TransferOut"/> و <see cref="MovementType.TransferIn"/>
    /// و <see cref="ReferenceType.Transfer"/> ثبت می‌شود.
    /// </remarks>
    public const string Stock_Transfer = "Inventory.Stock.Transfer";

    /// <summary>
    /// برگشت (Reversal) یک تراکنش اشتباه — فقط برای Admin یا کاربران با نقش ارشد.
    /// </summary>
    /// <remarks>
    /// <para><b>چرا این مجوز جدا از Stock.Adjust است؟</b></para>
    /// طبق ماتریس دسترسی سند ۳ (بخش ۸.۳):
    /// <list type="bullet">
    /// <item><b>Warehouse Operator:</b> می‌تواند Adjust بزند ولی <b>نمی‌تواند</b> Reverse بزند.</item>
    /// <item><b>Admin:</b> می‌تواند هر دو را انجام دهد.</item>
    /// </list>
    /// برگشت یک تراکنش، عملیات حساسی است که می‌تواند تاریخچه موجودی را تغییر دهد
    /// و باید تحت نظارت دقیق انجام شود.
    /// </remarks>
    public const string Stock_Reverse = "Inventory.Stock.Reverse";

    // ================================================================
    // مدیریت لیست‌های قیمت (PriceList) — سند ۳، بخش ۵
    // ================================================================

    /// <summary>
    /// مشاهده لیست‌های قیمت و قیمت‌های ثبت‌شده.
    /// </summary>
    public const string PriceList_View = "Inventory.PriceList.View";

    /// <summary>
    /// مدیریت کامل لیست‌های قیمت (ایجاد، ویرایش، حذف قیمت‌ها) — برای مدیران فروش یا انبار.
    /// </summary>
    public const string PriceList_Manage = "Inventory.PriceList.Manage";

    // ================================================================
    // گزارش‌ها (Reports)
    // ================================================================

    /// <summary>
    /// مشاهده گزارش‌های انبار و موجودی — برای تحلیلگران و مدیران.
    /// </summary>
    public const string Report_View = "Inventory.Report.View";

    // ================================================================
    // مدیریت دسترسی به منابع (Resource Access) — سند ۲، بخش ۷
    // ================================================================

    /// <summary>
    /// اعطا/لغو دسترسی کاربران به انبارهای خاص — فقط برای ادمین‌های سیستم.
    /// </summary>
    /// <remarks>
    /// طبق سند ۲، بخش ۷ (مدیریت دسترسی سطح منبع)، این یک عملیات مجزا و حیاتی است
    /// که باید Permission مستقل داشته باشد. کاربران با این مجوز می‌توانند دسترسی
    /// سایر کاربران به انبارها را مدیریت کنند، بدون اینکه به سایر عملیات انبار
    /// دسترسی داشته باشند.
    /// </remarks>
    public const string ResourceAccess_Manage = "Inventory.ResourceAccess.Manage";

    // ================================================================
    // دیکشنری توضیحات (Descriptions) برای استفاده در UI و گزارش‌ها
    // ================================================================

    /// <summary>
    /// توضیحات مجوزهای ماژول Inventory.
    /// </summary>
    /// <remarks>
    /// این دیکشنری در پنل مدیریت نقش‌ها برای نمایش نام خوانا به کاربران
    /// و در گزارش‌های حسابرسی برای ثبت جزئیات عملیات استفاده می‌شود.
    /// </remarks>
    public static readonly Dictionary<string, string> Descriptions = new()
    {
        // --- مدیریت کالاها (Product) ---
        [Product_View] = "مشاهده لیست و جزئیات کالاها",
        [Product_Create] = "ایجاد کالای جدید",
        [Product_Update] = "ویرایش اطلاعات کالا",
        [Product_Delete] = "حذف کالا (Soft Delete)",

        // --- مدیریت دسته‌بندی و واحدهای اندازه‌گیری ---
        [Category_Manage] = "مدیریت کامل دسته‌بندی کالاها (ایجاد، ویرایش، حذف)",
        [UnitOfMeasure_Manage] = "مدیریت کامل واحدهای اندازه‌گیری (ایجاد، ویرایش، حذف)",

        // --- مدیریت انبارها (Warehouse) ---
        [Warehouse_View] = "مشاهده لیست و جزئیات انبارها",
        [Warehouse_Create] = "ایجاد انبار جدید",
        [Warehouse_Update] = "ویرایش اطلاعات انبار",
        [Warehouse_Delete] = "حذف (غیرفعال‌سازی) انبار",

        // --- مدیریت تراکنش‌های موجودی (Stock) ---
        [Stock_View] = "مشاهده موجودی و تاریخچه تراکنش‌ها",
        [Stock_Adjust] = "تنظیم دستی موجودی (افزایش/کاهش)",
        [Stock_Transfer] = "انتقال موجودی بین انبارها",
        [Stock_Reverse] = "برگشت (Reversal) یک تراکنش اشتباه",

        // --- مدیریت لیست‌های قیمت (PriceList) ---
        [PriceList_View] = "مشاهده لیست‌های قیمت و قیمت‌های ثبت‌شده",
        [PriceList_Manage] = "مدیریت کامل لیست‌های قیمت (ایجاد، ویرایش، حذف قیمت‌ها)",

        // --- گزارش‌ها ---
        [Report_View] = "مشاهده گزارش‌های انبار و موجودی",

        // --- مدیریت دسترسی به منابع ---
        [ResourceAccess_Manage] = "اعطا/لغو دسترسی کاربران به انبارهای خاص"
    };
}
    // ================================================================
    // ماژول‌های آینده (برای توسعه‌پذیری)
    // ================================================================

    // --- ماژول تولید (Production) ---
    // public static class Production
    // {
    //     public const string Order_Manage = "Production.Order.Manage";
    //     public const string Recipe_Manage = "Production.Recipe.Manage";
    //     public const string WorkCenter_Manage = "Production.WorkCenter.Manage";
    //     // ...
    // }

    // --- ماژول کیفیت (Quality) ---
    // public static class Quality
    // {
    //     public const string Inspection_Manage = "Quality.Inspection.Manage";
    //     public const string Test_Manage = "Quality.Test.Manage";
    //     // ...
    // }

    // --- ماژول منابع انسانی (HR) ---
    // public static class Hr
    // {
    //     public const string Employee_Manage = "HR.Employee.Manage";
    //     public const string Attendance_Manage = "HR.Attendance.Manage";
    //     // ...
    // }

    // --- ماژول فروش (Sales) ---
    // public static class Sales
    // {
    //     public const string Order_Manage = "Sales.Order.Manage";
    //     public const string Customer_Manage = "Sales.Customer.Manage";
    //     // ...
    // }

    // --- ماژول خرید (Purchase) ---
    // public static class Purchase
    // {
    //     public const string Order_Manage = "Purchase.Order.Manage";
    //     public const string Vendor_Manage = "Purchase.Vendor.Manage";
    //     // ...
    // }

    // ================================================================
    // نکته: هر ماژول جدید باید حداقل شامل موارد زیر باشد:
    // 1. کلاس تو در تو با نام ماژول
    // 2. ثابت‌های رشته‌ای با الگوی {Module}.{Entity}.{Action}
    // 3. دیکشنری Descriptions برای نمایش نام‌های خوانا
    // 4. Seeder متناظر برای درج مجوزها در دیتابیس (در لایه Infrastructure)
    // ================================================================
}