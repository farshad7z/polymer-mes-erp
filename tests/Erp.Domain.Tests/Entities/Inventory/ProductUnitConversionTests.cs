using Erp.Domain.Entities.Inventory;
using FluentAssertions;
using Xunit;

namespace Erp.Domain.Tests.Entities.Inventory;

/// <summary>
/// تست‌های مربوط به ایجاد موجودیت <see cref="ProductUnitConversion"/>.
/// </summary>
/// <remarks>
/// این تست‌ها اعتبارسنجی‌های زیر را پوشش می‌دهند:
/// <list type="bullet">
/// <item>موفقیت در ایجاد با ضریب تبدیل مثبت و مقادیر مختلف پرچم‌های پیش‌فرض</item>
/// <item>شکست در ایجاد با ضریب تبدیل صفر یا منفی (که از نظر ریاضی بی‌معناست)</item>
/// <item>ایجاد یک تبدیل پیش‌فرض معتبر با ضریب ۱ و هر دو پرچم <c>IsDefaultForPurchase</c>
/// و <c>IsDefaultForSale</c> برابر با <c>true</c></item>
/// </list>
/// </remarks>
public class ProductUnitConversionTests
{
    [Fact]
    public void Create_WithPositiveConversionFactor_ShouldSucceed()
    {
        // Arrange & Act
        var conversion = ProductUnitConversion.Create(
            productId: Guid.NewGuid(),
            unitOfMeasureId: Guid.NewGuid(),
            conversionFactor: 24m,
            isDefaultForPurchase: true,
            isDefaultForSale: false);

        // Assert
        conversion.ConversionFactor.Should().Be(24m);
        conversion.IsDefaultForPurchase.Should().BeTrue();
        conversion.IsDefaultForSale.Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_WithNonPositiveConversionFactor_ShouldThrowArgumentException(decimal invalidFactor)
    {
        // Arrange & Act
        var act = () => ProductUnitConversion.Create(
            productId: Guid.NewGuid(),
            unitOfMeasureId: Guid.NewGuid(),
            conversionFactor: invalidFactor,
            isDefaultForPurchase: true,
            isDefaultForSale: false);

        // Assert
        act.Should().Throw<ArgumentException>()
           .WithParameterName("conversionFactor");
    }

    [Fact]
    public void Create_AsDefaultConversion_ShouldHaveFactorOfOneAndBothDefaultFlagsTrue()
    {
        // Arrange & Act
        var productId = Guid.NewGuid();
        var unitId = Guid.NewGuid();

        var conversion = ProductUnitConversion.Create(
            productId: productId,
            unitOfMeasureId: unitId,
            conversionFactor: 1m,
            isDefaultForPurchase: true,
            isDefaultForSale: true);

        // Assert
        conversion.ConversionFactor.Should().Be(1m);
        conversion.IsDefaultForPurchase.Should().BeTrue();
        conversion.IsDefaultForSale.Should().BeTrue();
    }
}