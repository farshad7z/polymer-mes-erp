using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;

namespace Erp.Web.Services;

/// <summary>
/// یک Wrapper حرفه‌ای و مقاوم حول HttpClient که به‌طور خودکار Access Token را به هر
/// درخواست اضافه می‌کند و در صورت انقضا، خودکار آن را Refresh می‌کند.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۲، بخش ۷.۳ (مدیریت نشست) و الگوی تثبیت‌شدهٔ سرویس‌های پروژه:</b></para>
/// <para><b>۱. چرا این کلاس لازم است؟</b></para>
/// بدون این لایهٔ میانی، هر صفحهٔ Blazor که به API نیاز دارد باید دستی هدر Authorization
/// را بسازد و منطق Refresh را تکرار کند — دقیقاً همان تکرار کدی که در سراسر
/// این پروژه (با Behaviorهای MediatR) حذف کردیم؛ این کلاس همان نقش را برای سمت Blazor ایفا می‌کند.
/// <para/>
/// <b>۲. سناریوی خودکارسازی Refresh:</b>
/// اگر یک درخواست با 401 Unauthorized برگردد (یعنی Access Token منقضی شده)، این کلاس
/// خودکار تلاش می‌کند با RefreshTokenCommand یک توکن جدید بگیرد و همان درخواست اصلی را
/// یک‌بار دیگر با توکن جدید تکرار کند — کاربر اصلاً متوجه این اتفاق پشت‌صحنه نمی‌شود،
/// مگر این‌که Refresh Token هم منقضی/نامعتبر باشد (که آن‌جا واقعاً باید به صفحهٔ Login هدایت شود).
/// <para/>
/// <b>۳. نکتهٔ معماری (جلوگیری از حلقهٔ بی‌نهایت):</b>
/// در متد <see cref="ExecuteRefreshAsync"/> از <c>httpClient.PostAsJsonAsync</c> مستقیم
/// استفاده شده است (نه از طریق <see cref="PostAsync"/> همین کلاس) تا از یک حلقهٔ بی‌نهایت
/// احتمالی جلوگیری شود — اگر خود درخواست Refresh هم 401 بگیرد و دوباره بخواهد Refresh کند،
/// این بی‌نهایت تکرار می‌شد. این یک تصمیم معماری آگاهانه و حیاتی است.
/// <para/>
/// <b>۴. مدیریت حافظه و منابع:</b>
/// این کلاس از <see cref="HttpClient"/> تزریق‌شده استفاده می‌کند و خودش مسئول
/// ایجاد یا Dispose آن نیست (طبق اصل Dependency Injection). مدیریت چرخهٔ حیات
/// HttpClient بر عهدهٔ DI Container است.
/// <para/>
/// <b>۵. مدیریت هم‌روندی (Concurrency) پیشرفته:</b>
/// با استفاده از کش کردن <see cref="Task"/> و <see cref="SemaphoreSlim"/>،
/// تضمین می‌شود که در صورت وقوع هم‌زمان چندین درخواست 401، فقط یک درخواست Refresh
/// به سرور ارسال شود و بقیه درخواست‌ها منتظر نتیجه‌ی همان یک درخواست بمانند.
/// این کار باعث صرفه‌جویی در منابع شبکه و سرور می‌شود.
/// <para/>
/// <b>۶. رعایت اصل DRY (Don't Repeat Yourself):</b>
/// تمام منطق ارسال، تشخیص 401 و Refresh در یک متد هسته به نام
/// <see cref="SendWithRetryAsync"/> متمرکز شده است تا از تکرار کد در متدهای
/// GET, POST, PUT, DELETE جلوگیری شود.
/// <para/>
/// <b>۷. پشتیبانی از <see cref="CancellationToken">:</b>
/// تمام متدهای عمومی از یک پارامتر اختیاری <see cref="CancellationToken"/>
/// پشتیبانی می‌کنند تا درخواست‌های طولانی‌مدت قابل لغو باشند.
/// <para/>
/// <b>۸. لاگ‌گذاری حرفه‌ای با <see cref="ILogger{TCategoryName}">:</b>
/// به‌جای <c>Console.WriteLine</c> از <see cref="ILogger{ErpApiClient}"/> استفاده شده است
/// تا لاگ‌ها در محیط‌های مختلف (توسعه، تست، تولید) قابل کنترل و پیکربندی باشند.
/// <para/>
/// <b>۹. سازگاری با اینترفیس <see cref="IAuthTokenStore"> فعلی:</b>
/// تمام فراخوانی‌های <see cref="IAuthTokenStore"/> بدون <see cref="CancellationToken"/>
/// انجام شده‌اند تا با پیاده‌سازی فعلی (که احتمالاً از CancellationToken پشتیبانی نمی‌کند) سازگار باشند.
/// </remarks>
public sealed class ErpApiClient(
    HttpClient httpClient,
    IAuthTokenStore tokenStore,
    CustomAuthenticationStateProvider authStateProvider,
    ILogger<ErpApiClient> logger)
{
    // ================================================================
    // ثابت‌های مسیر (Route Constants)
    // ================================================================

    /// <summary>
    /// مسیر Endpoint تمدید توکن در سرور.
    /// </summary>
    /// <remarks>
    /// چرا اینجا hardcode شده (نه در appsettings)؟ زیرا این مسیر یک
    /// قرارداد ثابت در Backend است و نیازی به پیکربندی در محیط‌های
    /// مختلف ندارد. در صورت تغییر، فقط همین یک نقطه به‌روزرسانی می‌شود.
    /// </remarks>
    private const string RefreshTokenEndpoint = "/api/v1/auth/refresh-token";

    // ================================================================
    // مدیریت هم‌روندی (Concurrency) با کش کردن Task
    // ================================================================

    /// <summary>
    /// قفل برای جلوگیری از ورود همزمان به بخش بحرانی (Critical Section) ساخت Task.
    /// </summary>
    /// <remarks>
    /// از <see cref="SemaphoreSlim"/> به‌جای <c>lock</c> استفاده شده است
    /// زیرا متدها <c>async</c> هستند و <c>lock</c> با <c>await</c> سازگار نیست.
    /// ظرفیت قفل ۱ است تا فقط یک Task ساخته شود.
    /// </remarks>
    private static readonly SemaphoreSlim RefreshLock = new(1, 1);

    /// <summary>
    /// تسک در حال اجرای Refresh را کش می‌کند تا درخواست‌های همزمان از نتیجه‌ی آن استفاده کنند.
    /// </summary>
    /// <remarks>
    /// <para><b>الگوی کش کردن Task (Task Caching):</b></para>
    /// اگر چندین درخواست همزمان 401 بگیرند، اولین درخواست یک Task جدید برای Refresh می‌سازد.
    /// سایر درخواست‌ها به‌جای ارسال درخواست جدید، منتظر همان Task می‌مانند.
    /// این کار تعداد درخواست‌های رفت‌وبرگشتی به سرور را به حداقل می‌رساند.
    /// <para/>
    /// <b>نکته:</b> این فیلد <c>static</c> نیست تا هر نمونه از کلاس، مدیریت
    /// هم‌روندی مختص به خود را داشته باشد. در سناریوی Blazor که هر کاربر
    /// یک نمونه (Scoped) دارد، این طراحی مناسب است.
    /// </remarks>
    private Task<bool>? _pendingRefreshTask;

    // ================================================================
    // متدهای عمومی (Public Methods) با پشتیبانی از CancellationToken
    // ================================================================

    /// <summary>
    /// ارسال درخواست POST با مدیریت خودکار Token، Refresh و Retry.
    /// </summary>
    /// <typeparam name="TRequest">نوع دادهٔ بدنهٔ درخواست.</typeparam>
    /// <param name="requestUri">آدرس Endpoint.</param>
    /// <param name="body">بدنهٔ درخواست (به‌صورت JSON serialized).</param>
    /// <param name="cancellationToken">توکن لغو عملیات (اختیاری).</param>
    /// <returns>پاسخ HTTP از سرور.</returns>
    /// <remarks>
    /// این متد با پارامتر اختیاری <see cref="CancellationToken"/> سازگاری
    /// با کدهای قبلی را حفظ کرده است. اگر نیازی به لغو ندارید، می‌توانید
    /// بدون ارسال این پارامتر، متد را صدا بزنید.
    /// </remarks>
    public Task<HttpResponseMessage> PostAsync<TRequest>(
        string requestUri,
        TRequest body,
        CancellationToken cancellationToken = default)
    {
        return SendWithRetryAsync(HttpMethod.Post, requestUri, body, cancellationToken);
    }

    /// <summary>
    /// ارسال درخواست GET با مدیریت خودکار Token، Refresh و Retry.
    /// </summary>
    /// <param name="requestUri">آدرس Endpoint.</param>
    /// <param name="cancellationToken">توکن لغو عملیات (اختیاری).</param>
    /// <returns>پاسخ HTTP از سرور.</returns>
    public Task<HttpResponseMessage> GetAsync(
        string requestUri,
        CancellationToken cancellationToken = default)
    {
        return SendWithRetryAsync<object?>(HttpMethod.Get, requestUri, null, cancellationToken);
    }

    /// <summary>
    /// ارسال درخواست PUT با مدیریت خودکار Token، Refresh و Retry.
    /// </summary>
    /// <typeparam name="TRequest">نوع دادهٔ بدنهٔ درخواست.</typeparam>
    /// <param name="requestUri">آدرس Endpoint.</param>
    /// <param name="body">بدنهٔ درخواست (به‌صورت JSON serialized).</param>
    /// <param name="cancellationToken">توکن لغو عملیات (اختیاری).</param>
    /// <returns>پاسخ HTTP از سرور.</returns>
    public Task<HttpResponseMessage> PutAsync<TRequest>(
        string requestUri,
        TRequest body,
        CancellationToken cancellationToken = default)
    {
        return SendWithRetryAsync(HttpMethod.Put, requestUri, body, cancellationToken);
    }

    /// <summary>
    /// ارسال درخواست DELETE با مدیریت خودکار Token، Refresh و Retry.
    /// </summary>
    /// <param name="requestUri">آدرس Endpoint.</param>
    /// <param name="cancellationToken">توکن لغو عملیات (اختیاری).</param>
    /// <returns>پاسخ HTTP از سرور.</returns>
    /// <remarks>
    /// <para><b>چرا DELETE هم اضافه شده است؟</b></para>
    /// برای تکمیل پوشش عملیات HTTP (CRUD) و یکدستی با سایر متدها.
    /// همچنین در بسیاری از سناریوهای ERP نیاز به حذف منابع داریم.
    /// </remarks>
    public Task<HttpResponseMessage> DeleteAsync(
        string requestUri,
        CancellationToken cancellationToken = default)
    {
        return SendWithRetryAsync<object?>(HttpMethod.Delete, requestUri, null, cancellationToken);
    }

    // ================================================================
    // متد هسته (Core Method) با منطق Retry و Refresh
    // ================================================================

    /// <summary>
    /// هسته‌ی اصلی ارسال درخواست با مدیریت خودکار Token، Refresh و Retry.
    /// </summary>
    /// <remarks>
    /// <para><b>چرا این متد ساخته شد؟</b></para>
    /// برای رعایت اصل DRY و جلوگیری از تکرار منطق یکسان در چهار متد GET, POST, PUT, DELETE.
    /// تمام سناریوهای مدیریت خطا، الحاق توکن، تشخیص 401 و Refresh در اینجا متمرکز شده‌اند.
    /// <para/>
    /// <b>جریان اجرا:</b>
    /// <list type="number">
    /// <item>الحاق Access Token به هدر Authorization.</item>
    /// <item>ارسال درخواست با متد HTTP مشخص.</item>
    /// <item>در صورت دریافت 401، تلاش برای تمدید Token.</item>
    /// <item>در صورت موفقیت، درخواست را با توکن جدید تکرار می‌کند.</item>
    /// <item>در صورت شکست، یک استثنای <see cref="UnauthorizedAccessException"/> پرتاب می‌کند.</item>
    /// </list>
    /// <para/>
    /// <b>مدیریت خطا:</b>
    /// <list type="bullet">
    /// <item><b>خطای لغو:</b> <see cref="OperationCanceledException"/> پرتاب و لاگ می‌شود.</item>
    /// <item><b>خطای شبکه:</b> <see cref="HttpRequestException"/> پرتاب و لاگ می‌شود.</item>
    /// <item><b>خطای تمدید توکن:</b> <see cref="UnauthorizedAccessException"/> با پیام مناسب پرتاب می‌شود.</item>
    /// <item><b>سایر خطاها:</b> <see cref="Exception"/> پرتاب و لاگ می‌شود.</item>
    /// </list>
    /// </remarks>
    private async Task<HttpResponseMessage> SendWithRetryAsync<TRequest>(
        HttpMethod method,
        string requestUri,
        TRequest? body,
        CancellationToken cancellationToken)
    {
        try
        {
            // ================================================================
            // مرحله ۱: الحاق Access Token به هدر Authorization
            // ================================================================
            await AttachAccessTokenAsync();

            // ================================================================
            // مرحله ۲: ارسال درخواست اصلی
            // ================================================================
            var response = await SendRequestAsync(method, requestUri, body, cancellationToken);

            // ================================================================
            // مرحله ۳: بررسی 401 و تلاش برای Refresh
            // ================================================================
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                logger.LogWarning("درخواست {Method} به {Uri} با 401 مواجه شد. تلاش برای تمدید توکن...", method, requestUri);

                var refreshed = await TryRefreshTokenAsync(cancellationToken);

                if (refreshed)
                {
                    // ============================================================
                    // مرحله ۴: در صورت موفقیت، توکن جدید را به هدر اضافه و درخواست را تکرار کن
                    // ============================================================
                    await AttachAccessTokenAsync();
                    response = await SendRequestAsync(method, requestUri, body, cancellationToken);
                }
                else
                {
                    // ============================================================
                    // مرحله ۵: در صورت شکست، کاربر باید دوباره وارد شود
                    // ============================================================
                    logger.LogError("تمدید توکن برای درخواست {Method} به {Uri} ناموفق بود.", method, requestUri);
                    throw new UnauthorizedAccessException("نشست شما منقضی شده است. لطفاً دوباره وارد شوید.");
                }
            }

            return response;
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("درخواست {Method} به {Uri} لغو شد", method, requestUri);
            throw;
        }
        catch (HttpRequestException httpEx)
        {
            logger.LogError(httpEx, "خطای شبکه در درخواست {Method} به {Uri}", method, requestUri);
            throw;
        }
        catch (Exception ex) when (ex is not UnauthorizedAccessException)
        {
            logger.LogError(ex, "خطای غیرمنتظره در درخواست {Method} به {Uri}", method, requestUri);
            throw;
        }
    }

    // ================================================================
    // ارسال واقعی درخواست (با ساخت دستی HttpRequestMessage برای قابلیت Retry)
    // ================================================================

    /// <summary>
    /// یک درخواست HTTP با متد و بدنه‌ی مشخص ارسال می‌کند.
    /// </summary>
    /// <remarks>
    /// <para><b>چرا از <see cref="HttpRequestMessage"/> دستی استفاده شده است؟</b></para>
    /// متدهای کمکی مانند <c>PostAsJsonAsync</c> و <c>PutAsJsonAsync</c> در پشت‌صحنه
    /// یک <see cref="HttpRequestMessage"/> می‌سازند، اما ما برای کنترل بیشتر روی هدرها
    /// و همچنین اطمینان از عدم تداخل در Retry، خودمان این شیء را می‌سازیم.
    /// همچنین این روش به ما اجازه می‌دهد که با یک متد واحد، همه‌ی متدهای HTTP را پوشش دهیم.
    /// <para/>
    /// <b>نکتهٔ مهم:</b> از <c>using</c> برای <see cref="HttpRequestMessage"/> استفاده شده است
    /// تا پس از ارسال، منابع آزاد شوند. این کار از نشت حافظه (Memory Leak) جلوگیری می‌کند.
    /// </remarks>
    private async Task<HttpResponseMessage> SendRequestAsync<TRequest>(
        HttpMethod method,
        string requestUri,
        TRequest? body,
        CancellationToken cancellationToken)
    {
        // ایجاد یک درخواست جدید برای هر بار ارسال (مهم برای سناریوی Retry)
        using var request = new HttpRequestMessage(method, requestUri);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        // ارسال درخواست و برگرداندن پاسخ
        return await httpClient.SendAsync(request, cancellationToken);
    }

    // ================================================================
    // الحاق Access Token به هدر Authorization
    // ================================================================

    /// <summary>
    /// Access Token را از TokenStore خوانده و به هدر Authorization اضافه می‌کند.
    /// </summary>
    /// <remarks>
    /// <para><b>مدیریت خطا در این متد:</b></para>
    /// این متد خطاها را نمی‌بلعد. اگر <see cref="IAuthTokenStore"/>
    /// نتواند توکن را بخواند، استثنا به لایه‌ی بالاتر منتقل می‌شود تا توسط
    /// <see cref="GlobalExceptionHandler"/> مدیریت شود. این کار باعث می‌شود
    /// خطاهای زیرساختی پنهان نشوند و عیب‌یابی آسان‌تر شود.
    /// <para/>
    /// <b>نکتهٔ امنیتی:</b>
    /// هدر Authorization هر بار بازنویسی می‌شود تا از استفادهٔ توکن قدیمی جلوگیری شود.
    /// </remarks>
    private async Task AttachAccessTokenAsync()
    {
        var (accessToken, _) = await tokenStore.GetTokensAsync();

        httpClient.DefaultRequestHeaders.Authorization =
            string.IsNullOrWhiteSpace(accessToken)
                ? null
                : new AuthenticationHeaderValue("Bearer", accessToken);
    }

    // ================================================================
    // نقطه‌ی ورود مدیریت هم‌روندی Refresh (با کش کردن Task)
    // ================================================================

    /// <summary>
    /// تلاش برای تمدید Access Token با مدیریت هوشمند هم‌روندی.
    /// </summary>
    /// <returns>
    /// <c>true</c> در صورت موفقیت؛ <c>false</c> در صورت نامعتبر بودن Refresh Token.
    /// </returns>
    /// <remarks>
    /// <para><b>الگوی کش کردن Task (Task Caching):</b></para>
    /// اگر یک درخواست Refresh در حال اجرا باشد، سایر درخواست‌های همزمان
    /// به‌جای ارسال درخواست جدید، منتظر همان Task می‌مانند. این کار باعث
    /// کاهش چشمگیر بار سرور و شبکه می‌شود.
    /// <para/>
    /// <b>جریان اجرا:</b>
    /// <list type="number">
    /// <item>بررسی می‌کند آیا <see cref="_pendingRefreshTask"/> موجود است؟</item>
    /// <item>اگر موجود بود، منتظر همان Task می‌ماند.</item>
    /// <item>اگر موجود نبود، وارد قفل می‌شود.</item>
    /// <item>دوباره بررسی می‌کند (Double-Check) تا از ساخته شدن دو Task جلوگیری کند.</item>
    /// <item>Task جدید ساخته شده و در <see cref="_pendingRefreshTask"/> کش می‌شود.</item>
    /// <item>پس از اتمام، کش پاک می‌شود و قفل آزاد می‌گردد.</item>
    /// </list>
    /// </remarks>
    private async Task<bool> TryRefreshTokenAsync(CancellationToken cancellationToken)
    {
        // اگر تسکی در حال اجراست، منتظر همان بمان
        if (_pendingRefreshTask is not null)
        {
            logger.LogDebug("درخواست تمدید توکن دیگری در حال اجراست. منتظر نتیجه‌ی آن می‌مانیم...");
            return await _pendingRefreshTask;
        }

        // ورود به بخش بحرانی برای ساخت Task
        await RefreshLock.WaitAsync(cancellationToken);
        try
        {
            // بررسی مجدد (Double-Check) در صورت رقابت
            if (_pendingRefreshTask is not null)
            {
                return await _pendingRefreshTask;
            }

            // ساخت Task جدید و کش کردن آن
            _pendingRefreshTask = ExecuteRefreshAsync(cancellationToken);
            return await _pendingRefreshTask;
        }
        finally
        {
            // پس از اتمام (موفق یا ناموفق)، کش را پاک می‌کنیم تا دفعه‌ی بعد دوباره ساخته شود
            _pendingRefreshTask = null;
            RefreshLock.Release();
        }
    }

    // ================================================================
    // اجرای واقعی عملیات Refresh (با حذف موقت هدر Authorization)
    // ================================================================

    /// <summary>
    /// ارسال درخواست تمدید توکن به سرور با مدیریت صحیح هدر Authorization.
    /// </summary>
    /// <remarks>
    /// <para><b>🔑 مهم‌ترین اصلاح معماری (رفع مشکل بحرانی):</b></para>
    /// در این متد، هدر <c>Authorization</c> را قبل از ارسال درخواست Refresh
    /// به‌طور موقت به <c>null</c> تنظیم می‌کنیم. دلیل:
    /// <list type="bullet">
    /// <item>هدر Authorization در حال حاضر حاوی Access Token منقضی‌شده است.</item>
    /// <item>اگر این هدر همراه درخواست Refresh ارسال شود، سرور آن را با 401 رد می‌کند.</item>
    /// <item>با پاک کردن موقت هدر، درخواست Refresh به‌درستی به سرور می‌رسد.</item>
    /// <item>پس از اتمام، هدر قبلی (یا null) به حالت اولیه بازمی‌گردد.</item>
    /// </list>
    /// <para/>
    /// <b>چرا اینجا مستقیم httpClient.PostAsJsonAsync زده می‌شود (نه از طریق متد PostAsync همین کلاس)؟</b>
    /// برای جلوگیری از یک حلقهٔ بی‌نهایت احتمالی — اگر خود درخواست Refresh هم 401 بگیرد
    /// و دوباره بخواهد Refresh کند، این بی‌نهایت تکرار می‌شد. این یک تصمیم معماری
    /// آگاهانه و حیاتی است.
    /// <para/>
    /// <b>مدیریت خطا:</b>
    /// <list type="bullet">
    /// <item><b>Refresh Token خالی:</b> <c>false</c> برگردانده می‌شود و توکن‌ها پاک می‌شوند.</item>
    /// <item><b>خطای HTTP (۴۰۱، ۴۰۰ و ...):</b> توکن‌ها پاک می‌شوند و <c>false</c> برگردانده می‌شود.</item>
    /// <item><b>پاسخ نامعتبر (JSON null):</b> <c>false</c> برگردانده می‌شود.</item>
    /// <item><b>خطای لغو:</b> <c>false</c> برگردانده می‌شود (بدون پاک‌سازی توکن).</item>
    /// <item><b>سایر خطاها:</b> لاگ می‌شوند و <c>false</c> برگردانده می‌شود.</item>
    /// </list>
    /// <para/>
    /// <b>نکتهٔ امنیتی:</b>
    /// در صورت شکست (به جز خطای لغو)، توکن‌های قدیمی پاک می‌شوند تا از تلاش‌های
    /// ناموفق بعدی جلوگیری شود. این کار مطابق با سناریوی سرقت توکن است.
    /// </remarks>
    private async Task<bool> ExecuteRefreshAsync(CancellationToken cancellationToken)
    {
        // ================================================================
        // مرحله ۱: دریافت Refresh Token از TokenStore
        // ================================================================
        var (_, refreshToken) = await tokenStore.GetTokensAsync();

        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            logger.LogWarning("Refresh Token خالی است — کاربر باید دوباره وارد شود.");
            await tokenStore.ClearTokensAsync();
            authStateProvider.NotifyUserChanged();
            return false;
        }

        // ================================================================
        // مرحله ۲: ذخیره‌ی هدر فعلی و پاک کردن موقت آن (کلید اصلی رفع مشکل)
        // ================================================================
        var oldAuthHeader = httpClient.DefaultRequestHeaders.Authorization;
        httpClient.DefaultRequestHeaders.Authorization = null;

        try
        {
            logger.LogInformation("ارسال درخواست تمدید Access Token به سرور...");

            // ============================================================
            // مرحله ۳: ارسال درخواست Refresh (بدون هدر Authorization)
            // ============================================================
            var response = await httpClient.PostAsJsonAsync(
                RefreshTokenEndpoint,
                new { RefreshTokenPlainText = refreshToken },
                cancellationToken);

            // ============================================================
            // مرحله ۴: بررسی پاسخ سرور
            // ============================================================
            if (!response.IsSuccessStatusCode)
            {
                // ⚠️ چرا توکن‌های قدیمی پاک می‌شوند؟
                // طبق سناریوی سرقت توکن (RefreshTokenHandler سمت سرور)، اگر این درخواست
                // شکست بخورد، یعنی Refresh Token دیگر معتبر نیست (یا سرقت تشخیص داده شده
                // و همه‌چیز باطل شده) — نگه‌داشتن توکن‌های بی‌فایده در مرورگر فقط باعث
                // تلاش‌های ناموفق بیشتر می‌شود.
                logger.LogWarning("درخواست تمدید توکن ناموفق بود. وضعیت: {StatusCode}", response.StatusCode);
                await tokenStore.ClearTokensAsync();
                authStateProvider.NotifyUserChanged();
                return false;
            }

            // ============================================================
            // مرحله ۵: Parse کردن پاسخ و ذخیره‌ی توکن‌های جدید
            // ============================================================
            var result = await response.Content.ReadFromJsonAsync<RefreshTokenApiResponse>(cancellationToken);

            if (result is null)
            {
                logger.LogWarning("پاسخ تمدید توکن نامعتبر است (null).");
                return false;
            }

            await tokenStore.SaveTokensAsync(result.AccessToken, result.RefreshToken);
            authStateProvider.NotifyUserChanged();

            logger.LogInformation("Access Token با موفقیت تمدید شد.");
            return true;
        }
        catch (OperationCanceledException)
        {
            // در صورت لغو، توکن‌ها را پاک نمی‌کنیم چون ممکن است کاربر عمداً درخواست را لغو کرده باشد
            logger.LogWarning("درخواست تمدید توکن لغو شد.");
            return false;
        }
        catch (HttpRequestException httpEx)
        {
            logger.LogError(httpEx, "خطای شبکه در تمدید توکن.");
            await tokenStore.ClearTokensAsync();
            authStateProvider.NotifyUserChanged();
            return false;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "خطای غیرمنتظره در تمدید توکن.");
            return false;
        }
        finally
        {
            // ============================================================
            // مرحله ۶: بازیابی هدر قبلی (بسیار مهم)
            // ============================================================
            httpClient.DefaultRequestHeaders.Authorization = oldAuthHeader;
        }
    }

    // ================================================================
    // DTOهای محلی (Local DTOs)
    // ================================================================

    /// <summary>
    /// پاسخ سرور برای درخواست تمدید توکن.
    /// </summary>
    private sealed record RefreshTokenApiResponse(
        string AccessToken,
        string RefreshToken
    );
}