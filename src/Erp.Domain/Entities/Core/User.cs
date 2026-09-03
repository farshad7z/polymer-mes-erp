using Erp.Domain.Common;

namespace Erp.Domain.Entities.Core;

/// <summary>
/// یک کاربر انسانی که به سیستم دسترسی (لاگین) دارد.
/// </summary>
/// <remarks>
/// 🎯 سناریوی کسب‌وکار (واقعیت کف کارخانه): در محیط‌های صنعتی، بسیاری از اپراتورها 
/// و تکنسین‌ها اصلاً آدرس ایمیل ندارند. اجبار آن‌ها به داشتن ایمیل باعث می‌شود مدیر سیستم 
/// مجبور به ساخت ایمیل‌های فیک شود. بنابراین، شناسه اصلی ورود Username (شماره پرسنلی) است 
/// و Email فقط یک کانال ارتباطی اختیاری باقی می‌ماند.
/// </remarks>
public class User : TenantEntity
{
    /// <summary>
    /// نام کاربری یکتا برای ورود به سیستم (معمولاً معادل شماره پرسنلی).
    /// این فیلد شناسه اصلی احراز هویت است.
    /// </summary>
    public string Username { get; private set; } = default!;

    /// <summary>
    /// آدرس ایمیل کاربر (اختیاری).
    /// چرا Nullable: چون در محیط‌های صنعتی، بسیاری از پرسنل (اپراتورها، کارگران) 
    /// ایمیل ندارند. این فیلد فقط برای کاربرانی که نیاز به اطلاع‌رسانی یا بازیابی رمز دارند استفاده می‌شود.
    /// </summary>
    public string? Email { get; private set; }

    /// <summary>
    /// هش رمز عبور — هرگز رمز خام ذخیره نمی‌شود.
    /// </summary>
    public string PasswordHash { get; private set; } = default!;

    public string FirstName { get; private set; } = default!;
    public string LastName { get; private set; } = default!;

    /// <summary>غیرفعال‌سازی کاربر بدون حذف — تا تاریخچه فعالیت‌های او دست‌نخورده بماند.</summary>
    public bool IsActive { get; private set; }

    /// <summary>برای گزارش کاربران فعال/غیرفعال و تشخیص حساب‌های متروک.</summary>
    public DateTime? LastLoginAt { get; private set; }

    /// <summary>
    /// کد پرسنلی (اختیاری).
    /// چرا Nullable: چون همه‌ی کاربران سیستم لزوماً کارمند رسمی نیستند (مثلاً پیمانکار).
    /// </summary>
    public string? PersonnelCode { get; private set; }

    /// <summary>
    /// شناسه اختیاری رکورد Employee مرتبط (سند ۶).
    /// </summary>
    public Guid? EmployeeId { get; private set; }

    /// <summary>
    /// آیا این کاربر به همه‌ی انبارهای شرکت دسترسی دارد (مثل Admin) — طبق سند
    /// ۲، بخش ۷.۳. اگر false باشد، دسترسی‌های واقعی از UserWarehouseAccess خوانده می‌شود.
    /// </summary>
    /// <remarks>
    /// چرا این فیلد لازم است (نه فقط تکیه بر رکوردهای UserWarehouseAccess):
    /// بدون این فلگ، برای کاربری که باید به «همه‌ی» انبارها (فعلی و آینده)
    /// دسترسی داشته باشد، باید هر انبار موجود و هر انبار جدید آینده را دستی
    /// در جدول واسط ثبت کرد — این تورم غیرضروری را حذف می‌کند.
    /// </remarks>
    public bool HasAccessToAllWarehouses { get; private set; }

    // و این متد رو کنار Deactivate/RecordLogin اضافه کن:

    /// <summary>
    /// اعطای دسترسی نامحدود به تمام انبارها (معمولاً فقط برای Admin).
    /// </summary>
    public void GrantAccessToAllWarehouses()
    {
        HasAccessToAllWarehouses = true;
        UpdatedAt = DateTime.UtcNow;
    }

    public void RevokeAccessToAllWarehouses()
    {
        HasAccessToAllWarehouses = false;
        UpdatedAt = DateTime.UtcNow;
    }

    private User() { }

    /// <summary>
    /// تنها راه مجاز ساخت یک کاربر جدید (Factory Method).
    /// </summary>
    public static User Create(
        string username,
        string passwordHash,
        string firstName,
        string lastName,
        string? email = null,         // اختیاری شد
        string? personnelCode = null,
        Guid? employeeId = null)
    {
        if (string.IsNullOrWhiteSpace(username))
            throw new ArgumentException("نام کاربری (یا شماره پرسنلی) نمی‌تواند خالی باشد.", nameof(username));

        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("رمز عبور نمی‌تواند خالی باشد.", nameof(passwordHash));

        return new User
        {
            Username = username.Trim().ToLowerInvariant(),
            // نرمال‌سازی ایمیل فقط در صورتی که مقدار داشته باشد
            Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant(),
            PasswordHash = passwordHash,
            FirstName = firstName,
            LastName = lastName,
            PersonnelCode = string.IsNullOrWhiteSpace(personnelCode) ? null : personnelCode.Trim(),
            EmployeeId = employeeId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
    }

    /// <summary>
    /// غیرفعال‌سازی کاربر (مثلاً پایان همکاری).
    /// </summary>
    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>ثبت زمان آخرین لاگین موفق.</summary>
    public void RecordLogin()
    {
        LastLoginAt = DateTime.UtcNow;
    }

    /// <summary>
    /// به‌روزرسانی لینک به رکورد پرسنلی.
    /// </summary>
    public void LinkToEmployee(Guid employeeId)
    {
        EmployeeId = employeeId;
        UpdatedAt = DateTime.UtcNow;
    }
}