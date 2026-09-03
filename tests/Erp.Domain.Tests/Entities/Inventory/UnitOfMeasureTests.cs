using Erp.Domain.Common;
using Erp.Domain.Entities.Inventory;
using FluentAssertions;
using Xunit;

namespace Erp.Domain.Tests.Entities.Inventory;

/// <summary>
/// تست‌های UnitOfMeasure — شامل تست پیاده‌سازی INullableTenantEntity (رفع مشکل #۱ Grok).
/// </summary>
public class UnitOfMeasureTests
{
    [Fact]
    public void CreateGlobal_ShouldHaveNullTenantId()
    {
        var unit = UnitOfMeasure.CreateGlobal("کیلوگرم", "kg", UnitType.Weight);

        // چرا این تست حیاتی است: تایید می‌کند واحد سراسری واقعاً TenantId
        // خالی دارد — پیش‌نیاز درست‌کارکردن فیلتر جدید INullableTenantEntity.
        unit.TenantId.Should().BeNull();
    }

    [Fact]
    public void CreateForTenant_ShouldHaveSpecifiedTenantId()
    {
        var tenantId = Guid.NewGuid();

        var unit = UnitOfMeasure.CreateForTenant(tenantId, "کارتن ۲۴تایی", "ctn24", UnitType.Count);

        unit.TenantId.Should().Be(tenantId);
    }

    [Fact]
    public void UnitOfMeasure_ShouldImplementINullableTenantEntity()
    {
        // چرا این تست به‌ظاهر بدیهی، ارزش دارد: تضمین می‌کند اگر روزی
        // کسی به‌اشتباه این Interface را از کلاس UnitOfMeasure حذف کند،
        // بلافاصله یک تست شکست می‌خورد — چون بدون این Interface، فیلتر
        // چندمستأجری این Entity را دیگر پوشش نمی‌دهد (رفع مشکل #۱ Grok).
        var unit = UnitOfMeasure.CreateGlobal("عدد", "pcs", UnitType.Count);

        unit.Should().BeAssignableTo<INullableTenantEntity>();
    }

    [Fact]
    public void CreateGlobal_WithEmptyName_ShouldThrow()
    {
        var act = () => UnitOfMeasure.CreateGlobal("", "kg", UnitType.Weight);

        act.Should().Throw<ArgumentException>().WithParameterName("name");
    }

    [Fact]
    public void CreateGlobal_WithEmptySymbol_ShouldThrow()
    {
        var act = () => UnitOfMeasure.CreateGlobal("کیلوگرم", "", UnitType.Weight);

        act.Should().Throw<ArgumentException>().WithParameterName("symbol");
    }
}