using Erp.Domain.Entities.Inventory;
using FluentAssertions;
using Xunit;

namespace Erp.Domain.Tests.Entities.Inventory;

/// <summary>تست‌های StorageLocation — Entity جدید این گفتگو (رفع مشکل #۵ Grok، تایید‌شده).</summary>
public class StorageLocationTests
{
    [Fact]
    public void Create_WithValidData_ShouldBeActive()
    {
        var location = StorageLocation.Create(
            warehouseId: Guid.NewGuid(), code: "A-03", name: "راهرو A - قفسه ۳",
            locationType: LocationType.Storage);

        location.IsActive.Should().BeTrue();
        location.LocationType.Should().Be(LocationType.Storage);
    }

    [Fact]
    public void Create_WithEmptyCode_ShouldThrow()
    {
        var act = () => StorageLocation.Create(
            Guid.NewGuid(), "", "نام", LocationType.Storage);

        act.Should().Throw<ArgumentException>().WithParameterName("code");
    }

    [Fact]
    public void Deactivate_WhenActive_ShouldSetIsActiveFalse()
    {
        var location = StorageLocation.Create(
            Guid.NewGuid(), "A-01", "قفسه ۱", LocationType.Picking);

        location.Deactivate();

        location.IsActive.Should().BeFalse();
    }
}