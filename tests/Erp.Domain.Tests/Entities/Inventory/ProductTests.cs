using Erp.Domain.Entities.Inventory;
using Erp.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace Erp.Domain.Tests.Entities.Inventory;

/// <summary>
/// تست‌های Entity Product — شامل تست متد جدید UpdateBasicInfo (رفع مشکل #۴ Grok).
/// </summary>
public class ProductTests
{
    private static Money DefaultCostPrice() => Money.Create(1000, "IRR");

    [Fact]
    public void Create_WithValidData_ShouldSucceedAndBeActive()
    {
        var product = Product.Create(
            sku: "P-001", name: "کالای تست", description: null, barcode: null,
            categoryId: Guid.NewGuid(), baseUnitOfMeasureId: Guid.NewGuid(),
            costPrice: DefaultCostPrice(), minimumStockLevel: 10);

        // چرا IsActive باید true باشد بلافاصله بعد از Create: طبق طراحی
        // Product.Create، هر کالای تازه‌ساخته‌شده به‌صورت پیش‌فرض فعال است.
        product.IsActive.Should().BeTrue();
        product.Sku.Should().Be("P-001");
    }

    [Fact]
    public void Create_WithEmptySku_ShouldThrow()
    {
        var act = () => Product.Create(
            sku: "", name: "کالای تست", description: null, barcode: null,
            categoryId: Guid.NewGuid(), baseUnitOfMeasureId: Guid.NewGuid(),
            costPrice: DefaultCostPrice(), minimumStockLevel: 0);

        act.Should().Throw<ArgumentException>().WithParameterName("sku");
    }

    [Fact]
    public void Create_WithNegativeMinimumStockLevel_ShouldThrow()
    {
        var act = () => Product.Create(
            sku: "P-001", name: "کالای تست", description: null, barcode: null,
            categoryId: Guid.NewGuid(), baseUnitOfMeasureId: Guid.NewGuid(),
            costPrice: DefaultCostPrice(), minimumStockLevel: -5);

        act.Should().Throw<ArgumentException>().WithParameterName("minimumStockLevel");
    }

    [Fact]
    public void Deactivate_WhenActive_ShouldSetIsActiveFalse()
    {
        var product = CreateSampleProduct();

        product.Deactivate();

        product.IsActive.Should().BeFalse();
    }

    [Fact]
    public void Deactivate_WhenAlreadyInactive_ShouldBeIdempotent()
    {
        // چرا این تست مهم است: طبق کامنت خود متد Deactivate («جلوگیری از
        // عملیات تکراری بی‌فایده»)، فراخوانی دوم نباید خطا بدهد یا رفتار
        // غیرمنتظره‌ای داشته باشد.
        var product = CreateSampleProduct();
        product.Deactivate();

        var act = () => product.Deactivate();

        act.Should().NotThrow();
        product.IsActive.Should().BeFalse();
    }

    [Fact]
    public void UpdateBasicInfo_WithValidData_ShouldUpdateFields()
    {
        // چرا این تست مستقیم رفع مشکل #۴ Grok را تایید می‌کند: تا این
        // گفتگو، این متد اصلاً وجود نداشت.
        var product = CreateSampleProduct();

        product.UpdateBasicInfo("نام جدید", "توضیح جدید", "1234567890", 25);

        product.Name.Should().Be("نام جدید");
        product.Description.Should().Be("توضیح جدید");
        product.Barcode.Should().Be("1234567890");
        product.MinimumStockLevel.Should().Be(25);
    }

    [Fact]
    public void UpdateBasicInfo_WithEmptyName_ShouldThrowAndNotChangeState()
    {
        var product = CreateSampleProduct();
        var originalName = product.Name;

        var act = () => product.UpdateBasicInfo("", null, null, 10);

        act.Should().Throw<ArgumentException>().WithParameterName("name");
        // چرا این خط اضافه هم چک می‌شود: تضمین می‌کند یک ورودی نامعتبر،
        // حالت قبلی Entity را نیمه‌تغییریافته باقی نمی‌گذارد.
        product.Name.Should().Be(originalName);
    }

    [Fact]
    public void SetCustomAttributes_ShouldStoreJsonAsIs()
    {
        // چرا این تست مستقیم رفع مشکل #۶ Grok را تایید می‌کند.
        var product = CreateSampleProduct();
        const string json = """{"color":"red","density":0.95}""";

        product.SetCustomAttributes(json);

        product.CustomAttributesJson.Should().Be(json);
    }

    private static Product CreateSampleProduct() => Product.Create(
        sku: "P-001", name: "کالای نمونه", description: null, barcode: null,
        categoryId: Guid.NewGuid(), baseUnitOfMeasureId: Guid.NewGuid(),
        costPrice: DefaultCostPrice(), minimumStockLevel: 10);
}