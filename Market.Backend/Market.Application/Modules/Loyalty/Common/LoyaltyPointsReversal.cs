using Market.Domain.Entities.Loyalty;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Loyalty.Common;

/// <summary>
/// Takes back the points of a refunded payment and puts the patient on the right tier.
/// Pure logic, no database, so it can be unit tested.
/// </summary>
public static class LoyaltyPointsReversal
{
    /// <returns>How many points were really taken back (never more than the patient has).</returns>
    public static int Reverse(LoyaltyAccountEntity account,int points, IReadOnlyCollection<LoyaltyTierEntity> tiers)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(points);

        var removed = Math.Min(points, account.LifetimePoints);

        account.LifetimePoints -= removed;
        account.PointsBalance = Math.Max(0, account.PointsBalance - points);
        account.TierId = LoyaltyTierResolver.Resolve(tiers, account.LifetimePoints).Id;

        return removed;
    }
}
