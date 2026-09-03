using Erp.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace Erp.Domain.Tests.ValueObjects;

/// <summary>
/// تست‌های Money — طبق سند ۲ (بخش ۱) و اصلاح این گفتگو (حذف گرد‌کردن سخت‌کدشده).
/// </summary>
public class MoneyTests
{
    [Fact]
    public void Create_WithValidAmountAndCurrency_ShouldSucceed()
    {
        var money = Money.Create(1000.5m, "irr");

        money.Amount.Should().Be(1000.5m);
        // چرا این تست: تایید می‌کند currencyCode به‌صورت خودکار Uppercase
        // می‌شود، صرف‌نظر از حروف ورودی — طبق طراحی اصلی Create.
        money.CurrencyCode.Should().Be("IRR");
    }

    [Fact]
    public void Create_ShouldNotRoundAmount()
    {
        // چرا این تست حیاتی است (تست مستقیم رفع باگ این گفتگو): تضمین
        // می‌کند دیگر هیچ گرد‌کردن خودکار به ۴ رقم اعشار در سطح Domain
        // اتفاق نمی‌افتد — این دقیقاً همان باگی بود که Grok کشف کرد.
        var money = Money.Create(1234.123456m, "USD");

        money.Amount.Should().Be(1234.123456m);
    }

    [Fact]
    public void Create_WithNegativeAmount_ShouldThrow()
    {
        var act = () => Money.Create(-10, "IRR");

        act.Should().Throw<ArgumentException>()
            .WithParameterName("amount");
    }

    [Theory]
    [InlineData("")]
    [InlineData("IR")]
    [InlineData("IRRR")]
    public void Create_WithInvalidCurrencyCode_ShouldThrow(string invalidCode)
    {
        var act = () => Money.Create(100, invalidCode);

        act.Should().Throw<ArgumentException>()
            .WithParameterName("currencyCode");
    }

    [Fact]
    public void Add_WithSameCurrency_ShouldSucceed()
    {
        var a = Money.Create(100, "IRR");
        var b = Money.Create(50, "IRR");

        var result = a.Add(b);

        result.Amount.Should().Be(150);
        result.CurrencyCode.Should().Be("IRR");
    }

    [Fact]
    public void Add_WithDifferentCurrency_ShouldThrow()
    {
        // چرا این تست حیاتی است: طبق سند ۲ (بخش ۱)، دقیقاً همین سناریو —
        // جمع سهوی ارزهای مختلف — دلیل اصلی وجود Money Value Object بود.
        var irr = Money.Create(100, "IRR");
        var usd = Money.Create(100, "USD");

        var act = () => irr.Add(usd);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Subtract_WithSameCurrency_ShouldSucceed()
    {
        var a = Money.Create(100, "IRR");
        var b = Money.Create(30, "IRR");

        var result = a.Subtract(b);

        result.Amount.Should().Be(70);
    }

    [Fact]
    public void Zero_ShouldReturnMoneyWithZeroAmount()
    {
        var zero = Money.Zero("IRR");

        zero.Amount.Should().Be(0);
        zero.CurrencyCode.Should().Be("IRR");
    }
}