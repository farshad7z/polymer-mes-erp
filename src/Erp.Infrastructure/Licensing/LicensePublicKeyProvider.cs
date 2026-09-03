using System.Security.Cryptography;

namespace Erp.Infrastructure.Licensing;

/// <summary>
/// مسئول بارگذاری کلید عمومی RSA که برای تایید امضای فایل‌های لایسنس استفاده می‌شود.
/// </summary>
/// <remarks>
/// چرا این کلید داخل کد Embed می‌شود: کلید عمومی هیچ ریسک امنیتی‌ای در فاش‌شدن ندارد 
/// و فقط «تایید» می‌کند. Embed کردن آن جلوگیری می‌کند از اینکه یک مشتری بدخواه فایل 
/// کلید عمومی کنار برنامه را با کلید جعلی خودش عوض کند.
/// </remarks>
public static class LicensePublicKeyProvider
{
    // TODO: این مقدار را با محتوای واقعی کلید عمومی جدید (خروجی اجرای مجدد
    // key_maker.py) جایگزین کن. این باید دقیقاً کلید عمومی متناظر با همان
    // کلید خصوصی باشد که ابزار Python برای امضا استفاده می‌کند — وگرنه
    // هیچ لایسنسی معتبر تشخیص داده نمی‌شود.
    // این مقدار را با محتوای واقعی license_public_key.pem (کلید جدید و امن) پر کن —
    // نکته حیاتی: این باید کلید عمومی متناظر با همان کلید خصوصی باشد که
    // ابزار Python برای امضا استفاده می‌کند، وگرنه هیچ لایسنسی معتبر تشخیص داده نمی‌شود.
    private const string PublicKeyPem = """
        -----BEGIN PUBLIC KEY-----
        MIICIjANBgkqhkiG9w0BAQEFAAOCAg8AMIICCgKCAgEA1U8e6M3eQ+kcVaijRTu9
        +7cBw7zQIf2QyXPPDjf/7e31LMVbFcBVh9N308go4GtKffprUqzZQaDWNRUjhYLO
        /etxKCrpRSUncOa4idNHnc7oVZPEKDZ/EixGBijtofCn0PHbPU6fY10fY394dEbw
        Onr3T8wWm0lQ8k3VBjOECWrM4e/Lp/0tUU541ZGdT9AVGftbO/6FT+cL9cHJB0H3
        7Njqb47BzwOrVjBnALzNJuQjPGTUE/bCQJMMNofoh0sp0BjU4GBC2oPhgBFpFxio
        Z/lupz0vMH6Fdd9wlhSSkqEn8z6sBYjp7n6JduHB1Y74ncQVq3s0ESp32SIVeRo5
        VZTYYNkRfGgCZo4GkLCxUGSzJiRq8AziCe+ISuQxg/i62cuT1+zpBxci6DrF2+V2
        OtJ/UZjAGohGC4ridDW8bjQ7ME0z3Q2npHk3fRIKF2riUHbh6X0l60cdiRSNuTAJ
        g6pAc6tGOZOJgXgN5oEIwxRXhfOZduSOWaPtI2XJrv58b4TDWhSrILmvWIhie8+3
        Hel/T9Frd2X9rUsAi16MWI/d/Vy36Lkd+Do+qkapcpt7RahoKu8hxi2mBfjsogVr
        utNo6ykVNh5bwKLv6pF2LIqynnn3sKhlW3vGb0WzoCHvi5gafeg8U/q+aU9oig5R
        tg15lna3LQcptlm4Iuz49ncCAwEAAQ==
        -----END PUBLIC KEY-----
        """;

    /// <summary>
    /// نمونه‌ی RSA که یک‌بار ساخته شده و در طول عمر برنامه در حافظه می‌ماند.
    /// </summary>
    /// <remarks>
    /// چرا static readonly: به‌جای ساختن یک شیء جدید RSA در هر بار فراخوانی متد (که سربار دارد)،
    /// این شیء فقط یک‌بار در زمان بارگذاری کلاس ساخته می‌شود. از آنجا که این یک کلید عمومی است 
    /// و هرگز تغییر نمی‌کند، این روش هم از نظر عملکردی بهینه‌تر است و هم از نظر مدیریت حافظه ایمن‌تر.
    /// </remarks>
    private static readonly RSA _rsaPublicKey = CreateRsaKey();

    private static RSA CreateRsaKey()
    {
        var rsa = RSA.Create();
        rsa.ImportFromPem(PublicKeyPem);
        return rsa;
    }

    /// <summary>
    /// کلید عمومی آماده برای اعتبارسنجی را برمی‌گرداند.
    /// </summary>
    public static RSA GetRsaPublicKey() => _rsaPublicKey;
}