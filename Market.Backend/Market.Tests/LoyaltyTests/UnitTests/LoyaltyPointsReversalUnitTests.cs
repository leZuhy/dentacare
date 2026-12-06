using Market.Application.Modules.Loyalty.Common;
using Market.Domain.Entities.Loyalty;

namespace Market.Tests.LoyaltyTests.UnitTests;

public class LoyaltyPointsReversalUnitTests
{
    // Same tiers as the seed: Bronze 0, Silver 500, Gold 1500
    private static readonly LoyaltyTierEntity[] Tiers =
    [
        new() { Id = 1, Name = "Bronze", MinPoints = 0, DiscountPercent = 0m },
        new() { Id = 2, Name = "Silver", MinPoints = 500, DiscountPercent = 5m },
        new() { Id = 3, Name = "Gold", MinPoints = 1500, DiscountPercent = 10m }
    ];

    [Fact]
    public void Reverse_MorePointsThanPatientHas_StopsAtZero()
    {
        var account = new LoyaltyAccountEntity { TierId = 1, PointsBalance = 100, LifetimePoints = 100 };

        var removed = LoyaltyPointsReversal.Reverse(account, 150, Tiers);

        Assert.Equal(100, removed);
        Assert.Equal(0, account.PointsBalance);
        Assert.Equal(0, account.LifetimePoints);
    }

    [Fact]
    public void Reverse_FallsBelowThreshold_LowersTier()
    {
        var account = new LoyaltyAccountEntity { TierId = 2, PointsBalance = 600, LifetimePoints = 600 };

        LoyaltyPointsReversal.Reverse(account, 200, Tiers);

        Assert.Equal(400, account.LifetimePoints);
        Assert.Equal(1, account.TierId);
    }

    [Fact]
    public void Reverse_StaysAboveThreshold_KeepsTier()
    {
        var account = new LoyaltyAccountEntity { TierId = 3, PointsBalance = 1700, LifetimePoints = 1700 };

        LoyaltyPointsReversal.Reverse(account, 100, Tiers);

        Assert.Equal(1600, account.LifetimePoints);
        Assert.Equal(3, account.TierId);
    }

    [Fact]
    public void Reverse_NegativePoints_ThrowsArgumentOutOfRangeException()
    {
        var account = new LoyaltyAccountEntity { TierId = 1, PointsBalance = 100, LifetimePoints = 100 };

        Assert.Throws<ArgumentOutOfRangeException>(() => LoyaltyPointsReversal.Reverse(account, -5, Tiers));
    }
}