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
    public void Calculate_ZeroDiscount_TotalEqualsSubtotal()
    {
        var result = InvoiceCalculator.Calculate([50m, 80m], 0m);

        Assert.Equal(0m, result.DiscountBam);
        Assert.Equal(result.SubtotalBam, result.TotalBam);
    }

    [Fact]
    public void Calculate_Discount_IsSubtractedFromSubtotal()
    {
        var result = InvoiceCalculator.Calculate([50m, 80m], 13m);

        Assert.Equal(new InvoiceAmounts(130m, 13m, 117m), result);
    }

    [Fact]
    public void Calculate_DiscountBiggerThanSubtotal_TotalIsZero()
    {
        var result = InvoiceCalculator.Calculate([50m], 300m);

        Assert.Equal(new InvoiceAmounts(50m, 50m, 0m), result);
    }

    [Fact]
    public void Calculate_DiscountWithMoreDecimals_IsRoundedAwayFromZero()
    {
        var result = InvoiceCalculator.Calculate([100m], 10.005m);

        Assert.Equal(new InvoiceAmounts(100m, 10.01m, 89.99m), result);
    }

    [Fact]
    public void Calculate_NegativeDiscount_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => InvoiceCalculator.Calculate([50m], -1m));
    }

    [Fact]
    public void Calculate_NoItems_Throws()
    {
        Assert.Throws<ArgumentException>(() => InvoiceCalculator.Calculate([], 0m));
    }
}