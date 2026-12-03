using Market.Domain.Entities.Billing;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Loyalty.Common;

/// <summary>
/// Awards loyalty points for a payment (1 point per paid KM) and moves the patient to the right tier.
/// Does not save: the caller saves the points together with the payment.
/// </summary>
public sealed class LoyaltyPointsService(IAppDbContext ctx)
{
    public async Task AwardForPaymentAsync(int patientId, PaymentEntity payment, CancellationToken ct)
    {
        var account = await ctx.LoyaltyAccounts
            .FirstOrDefaultAsync(x => x.PatientId == patientId, ct)
            ?? throw new MarketConflictException("Loyalty racun pacijenta nije pronaden.");


        var points = (int)Math.Floor(payment.AmountBam);

        account.PointsBalance += points;
        account.LifetimePoints += points;
        payment.PointsAwarded = points;

        var tiers = await ctx.LoyaltyTiers.AsNoTracking().ToListAsync(ct);
        account.TierId = LoyaltyTierResolver.Resolve(tiers, account.LifetimePoints).Id;
    }
}
