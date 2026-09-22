using Erp.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Erp.Infrastructure.Persistence;

/// <summary>
/// این کلاس فقط توسط ابزار خط‌فرمان `dotnet ef` استفاده می‌شود (نه توسط
/// خود برنامه در زمان اجرای واقعی).
/// </summary>
/// <remarks>
/// چرا این کلاس لازم است: طبق طراحی سند ۲، ErpDbContext یک وابستگی
/// (ITenantProvider) در Constructor خودش دارد که معمولاً توسط DI Container
/// واقعی برنامه (در Program.cs) تزریق می‌شود. اما ابزار `dotnet ef
/// migrations add`، برای ساختن یک نمونه از DbContext در زمان طراحی
/// (Design-Time)، یک محیط بسیار سبک و موقتی بالا می‌آورد که DI کامل
/// برنامه را اجرا نمی‌کند — پس نمی‌داند ITenantProvider را چطور بسازد.
///
/// این Factory، یک مسیر جایگزین و ساده به ابزار EF می‌دهد: «برای ساختن
/// DbContext فقط برای Migration، این‌جوری عمل کن»، بدون نیاز به راه‌اندازی
/// کامل برنامه.
/// </remarks>
public class ErpDbContextFactory : IDesignTimeDbContextFactory<ErpDbContext>
{
    public ErpDbContext CreateDbContext(string[] args)
    {

        var basePath = ResolveApiProjectPath();
        var configuration = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                $"Connection string not found. Looked in: {basePath}");

        var optionsBuilder = new DbContextOptionsBuilder<ErpDbContext>();
        optionsBuilder.UseNpgsql(connectionString);

        return new ErpDbContext(optionsBuilder.Options, new DesignTimeTenantProvider());

        //var optionsBuilder = new DbContextOptionsBuilder<ErpDbContext>();

        //// چرا این Connection String مستقیم اینجا نوشته می‌شود (نه خوانده از
        //// appsettings.json): این کلاس فقط زمان Migration اجرا می‌شود، نه در
        //// Production؛ برای سادگی و جلوگیری از خطاهای مسیر فایل، همان 
        //// Connection String محیط توسعه محلی (که در docker-compose.yml هم 
        //// تعریف کردیم) مستقیم اینجا استفاده می‌شود. این یک Secret واقعی 
        //// Production نیست، پس مشکلی با قرار گرفتن در Git ندارد.
        //optionsBuilder.UseNpgsql(
        //    "Host=localhost;Port=5434;Database=erp_db;Username=erp_user;Password=ERpApp1405new");

        //// چرا اینجا یک پیاده‌سازی «Dummy» ساده از ITenantProvider ساخته
        //// می‌شود: برای Migration، مقدار واقعی TenantId اصلاً اهمیتی ندارد 
        //// (چون Migration فقط ساختار جدول‌ها را می‌سازد، نه داده‌ای می‌خواند) 
        //// — فقط باید Constructor بدون خطا اجرا شود.
        //return new ErpDbContext(optionsBuilder.Options, new DesignTimeTenantProvider());
    }
    private static string ResolveApiProjectPath()
    {
        var candidates = new[]
        {
        Path.Combine(Directory.GetCurrentDirectory(), "src", "Erp.Api"),
        Path.Combine(Directory.GetCurrentDirectory(), "Erp.Api"),
        Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", "Erp.Api")),
        Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "src", "Erp.Api")),
    };

        var found = candidates.FirstOrDefault(p =>
            File.Exists(Path.Combine(p, "appsettings.json")) ||
            File.Exists(Path.Combine(p, "appsettings.Development.json")));

        return found
            ?? throw new DirectoryNotFoundException(
                "Could not locate Erp.Api appsettings. Run from repo root or fix paths. Tried:\n"
                + string.Join("\n", candidates));
    }
    private class DesignTimeTenantProvider : ITenantProvider
    {
        public Guid GetCurrentTenantId() => Guid.Empty;
    }
}