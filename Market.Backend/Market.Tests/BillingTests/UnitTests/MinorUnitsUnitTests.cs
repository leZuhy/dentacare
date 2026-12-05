using Market.Application.Modules.Billing.Payments;

namespace Market.Tests.BillingTests.UnitTests;

public class MinorUnitsUnitTests
{
    [Theory]
    [InlineData(25.56, 2556)]
    [InlineData(50, 5000)]
    [InlineData(0.01, 1)]
    [InlineData(0, 0)]
    public void ToMinorUnits_TwoDecimals_ReturnsWholeNumber(decimal amount, long expected)
    {
        Assert.Equal(expected, MinorUnits.ToMinorUnits(amount));
    }

    [Fact]
    public void ToMinorUnits_MoreThanTwoDecimals_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => MinorUnits.ToMinorUnits(1.005m));
    }

    [Fact]
    public void ToMinorUnits_Negative_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MinorUnits.ToMinorUnits(-1m));
    }

    [Fact]
    public void FromMinorUnits_ReturnsAmountWithTwoDecimals()
    {
        Assert.Equal(25.56m, MinorUnits.FromMinorUnits(2556));
    }

    [Fact]
    public void ToMinorUnits_ThenFromMinorUnits_ReturnsSameAmount()
    {
        Assert.Equal(123.50m, MinorUnits.FromMinorUnits(MinorUnits.ToMinorUnits(123.50m)));
    }
}