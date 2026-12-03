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
}
