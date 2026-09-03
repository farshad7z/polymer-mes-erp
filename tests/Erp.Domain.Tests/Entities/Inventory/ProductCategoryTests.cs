using Erp.Domain.Entities.Inventory;
using FluentAssertions;
using Xunit;

namespace Erp.Domain.Tests.Entities.Inventory;

public class ProductCategoryTests
{
    [Fact]
    public void Create_AsRootCategory_ShouldHaveNullParent()
    {
        var category = ProductCategory.Create("مواد اولیه");

        category.ParentCategoryId.Should().BeNull();
    }

    [Fact]
    public void Create_AsChildCategory_ShouldHaveSpecifiedParent()
    {
        var parentId = Guid.NewGuid();

        var category = ProductCategory.Create("مواد اولیه پلیمری", parentId);

        category.ParentCategoryId.Should().Be(parentId);
    }

    [Fact]
    public void Create_WithEmptyName_ShouldThrow()
    {
        var act = () => ProductCategory.Create("");

        act.Should().Throw<ArgumentException>().WithParameterName("name");
    }
}