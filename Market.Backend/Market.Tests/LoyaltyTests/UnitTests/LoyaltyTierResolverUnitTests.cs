using Market.Application.Modules.Loyalty.Common;
using Market.Domain.Entities.Loyalty;

namespace Market.Tests.LoyaltyTests.UnitTests;

public class LoyaltyTierResolverUnitTests
{
    // Same tiers as the seed: Bronze 0, Silver 500, Gold 1500
    private static readonly LoyaltyTierEntity[] Tiers =
    [
        new() { Name = "Bronze", MinPoints = 0, DiscountPercent = 0m },
        new() { Name = "Silver", MinPoints = 500, DiscountPercent = 5m },
        new() { Name = "Gold", MinPoints = 1500, DiscountPercent = 10m }
    ];

    [Fact]
    public void Resolve_ExactlyOnThreshold_ReturnsThatTier()
    {
        var tier = LoyaltyTierResolver.Resolve(Tiers, 500);

        Assert.Equal("Silver", tier.Name);
    }

    [Fact]
    public void Resolve_OnePointBelowThreshold_ReturnsLowerTier()
    {
        var tier = LoyaltyTierResolver.Resolve(Tiers, 499);

        Assert.Equal("Bronze", tier.Name);
    }

    [Fact]
    public void Resolve_AboveHighestThreshold_ReturnsHighestTier()
    {
        var tier = LoyaltyTierResolver.Resolve(Tiers, 5000);

        Assert.Equal("Gold", tier.Name);
    }

    [Fact]
    public void Resolve_NoMatchingTier_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => LoyaltyTierResolver.Resolve([], 100));
    }
}