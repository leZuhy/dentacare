using Market.Application.Modules.Billing.Invoices;

namespace Market.Tests.BillingTests.UnitTests;

public class InvoiceCalculatorUnitTests
{
    [Fact]
    public void Calculate_SameServiceMoreTimes_SumsEveryRow()
    {
        // Checkup 50, filling twice 80, x-ray 20.50
        var result = InvoiceCalculator.Calculate([50m, 80m, 80m, 20.50m], 0m);

        Assert.Equal(230.50m, result.SubtotalBam);
        Assert.Equal(230.50m, result.TotalBam);
    }

    [Fact]
    public void Calculate_OnlyBookedService_TotalIsServicePrice()
    {
        var result = InvoiceCalculator.Calculate([50m], 0m);

        Assert.Equal(new InvoiceAmounts(50m, 0m, 50m), result);
    }

    [Fact]
    public void Calculate_ZeroPercent_TotalEqualsSubtotal()
    {
        var result = InvoiceCalculator.Calculate([50m, 80m], 0m);

        Assert.Equal(0m, result.DiscountBam);
        Assert.Equal(result.SubtotalBam, result.TotalBam);
    }

    [Fact]
    public void Calculate_FivePercent_IsSubtractedFromSubtotal()
    {
        // Silver: 5 % of 130 = 6.50
        var result = InvoiceCalculator.Calculate([50m, 80m], 5m);

        Assert.Equal(new InvoiceAmounts(130m, 6.50m, 123.50m), result);
    }

    [Fact]
    public void Calculate_TenPercent_IsSubtractedFromSubtotal()
    {
        // Gold: 10 % of 230.50 = 23.05
        var result = InvoiceCalculator.Calculate([50m, 80m, 80m, 20.50m], 10m);

        Assert.Equal(new InvoiceAmounts(230.50m, 23.05m, 207.45m), result);
    }

    [Fact]
    public void Calculate_FortyPercent_MaxTierDiscount()
    {
        var result = InvoiceCalculator.Calculate([50m], 40m);

        Assert.Equal(new InvoiceAmounts(50m, 20m, 30m), result);
    }

    [Fact]
    public void Calculate_HalfFening_IsRoundedAwayFromZero()
    {
        // 5 % of 230.50 = 11.525 -> 11.53 (banker's rounding would give 11.52)
        var result = InvoiceCalculator.Calculate([50m, 80m, 80m, 20.50m], 5m);

        Assert.Equal(new InvoiceAmounts(230.50m, 11.53m, 218.97m), result);
    }

    [Fact]
    public void Calculate_HundredPercent_TotalIsZero()
    {
        var result = InvoiceCalculator.Calculate([50m], 100m);

        Assert.Equal(new InvoiceAmounts(50m, 50m, 0m), result);
    }

    [Fact]
    public void Calculate_NegativePercent_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => InvoiceCalculator.Calculate([50m], -1m));
    }

    [Fact]
    public void Calculate_PercentOver100_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => InvoiceCalculator.Calculate([50m], 100.01m));
    }

    [Fact]
    public void Calculate_NoItems_Throws()
    {
        Assert.Throws<ArgumentException>(() => InvoiceCalculator.Calculate([], 0m));
    }
}