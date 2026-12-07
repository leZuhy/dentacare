using Market.Application.Modules.Ratings;

namespace Market.Tests.RatingTests.UnitTests;

public class RatingAverageUnitTests
{
    [Fact]
    public void From_NoRatings_ReturnsNull()
    {
        Assert.Null(RatingAverage.From(0, 0));
    }

    [Fact]
    public void From_OneRating_ReturnsThatScore()
    {
        Assert.Equal(4.0m, RatingAverage.From(4, 1));
    }

    [Fact]
    public void From_ExactAverage_IsNotChanged()
    {
        // 5 + 4 = 9, 9 / 2 = 4.5
        Assert.Equal(4.5m, RatingAverage.From(9, 2));
    }

    [Fact]
    public void From_Midpoint_RoundsUp()
    {
        // 5 + 4 + 4 + 4 = 17, 17 / 4 = 4.25 -> 4.3 (not 4.2, as default C# rounding would give)
        Assert.Equal(4.3m, RatingAverage.From(17, 4));
    }

    [Fact]
    public void From_MidpointThatDoubleCannotStore_RoundsUp()
    {
        // 87 / 20 = 4.35 -> 4.4 (as double it would be 4.3499... -> 4.3)
        Assert.Equal(4.4m, RatingAverage.From(87, 20));
    }

    [Fact]
    public void From_RepeatingDecimal_RoundsToOneDecimal()
    {
        // 5 + 4 + 4 = 13, 13 / 3 = 4.333... -> 4.3
        Assert.Equal(4.3m, RatingAverage.From(13, 3));
    }
}
