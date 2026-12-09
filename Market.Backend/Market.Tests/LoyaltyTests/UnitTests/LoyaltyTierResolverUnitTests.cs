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

    [Fact]
    public void ResolveNext_FromBaseTier_ReturnsSilverNotGold()
    {
        var next = LoyaltyTierResolver.ResolveNext(Tiers, 0);

        Assert.NotNull(next);
        Assert.Equal("Silver", next.Name);
    }

    [Fact]
    public void ResolveNext_FromHighestTier_ReturnsNull()
    {
        var next = LoyaltyTierResolver.ResolveNext(Tiers, 1500);

        Assert.Null(next);
    }

    [Fact]
    public void ResolveNext_TiersInMixedOrder_ReturnsClosestHigherTier()
    {
        LoyaltyTierEntity[] mixed = [Tiers[2], Tiers[0], Tiers[1]];

        var next = LoyaltyTierResolver.ResolveNext(mixed, 0);

        Assert.NotNull(next);
        Assert.Equal("Silver", next.Name);
    }
}