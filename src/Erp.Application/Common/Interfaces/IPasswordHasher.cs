namespace Erp.Application.Common.Interfaces;

/// <summary>
/// مسئول هش‌کردن و اعتبارسنجی رمز عبور. پیاده‌سازی واقعی در Erp.Infrastructure
/// انجام می‌شود (طبق قانون رفرنس سند ۱، بخش ۳: Application فقط به این
/// Interface وابسته است، نه به جزئیات الگوریتم BCrypt).
/// </summary>
public interface IPasswordHasher
{
    /// <summary>رمز عبور خام را هش می‌کند — خروجی این متد چیزی است که در User.PasswordHash ذخیره می‌شود.</summary>
    string Hash(string plainPassword);

    /// <summary>بررسی می‌کند آیا رمز خام واردشده، با هش ذخیره‌شده مطابقت دارد یا نه.</summary>
    bool Verify(string plainPassword, string passwordHash);
}