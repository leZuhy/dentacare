using Market.Domain.Entities.Loyalty;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Loyalty.Common;

/// <summary>
/// Picks the loyalty tier for the given lifetime points. Pure logic, no database, so it can be unit tested.
/// </summary>
public static class LoyaltyTierResolver
{
    public static LoyaltyTierEntity Resolve(IReadOnlyCollection<LoyaltyTierEntity> tiers, int lifetimePoints)
    {
        var tier = tiers
            .Where(x => x.MinPoints <= lifetimePoints)
            .OrderByDescending(x => x.MinPoints)
            .FirstOrDefault();

        return tier ?? throw new ArgumentException("No loyalty tier matches the given points.", nameof(tiers));
    }

    /// <summary>
    /// The next tier above the current one, or null when the current tier is the highest.
    /// </summary>
    public static LoyaltyTierEntity? ResolveNext(IReadOnlyCollection<LoyaltyTierEntity> tiers, int currentTierMinPoints)
    {
        return tiers
            .Where(x => x.MinPoints > currentTierMinPoints)
            .OrderBy(x => x.MinPoints)
            .FirstOrDefault();
    }
}
