using Market.Domain.Entities.Billing;
using Market.Domain.Entities.Loyalty;

namespace Market.Application.Modules.Loyalty.Common;

/// <summary>
/// Awards loyalty points for a payment (1 point per paid KM) and takes them back on a refund.
/// Also moves the patient to the right tier.
/// Does not save: the caller saves the points together with the payment or refund.
/// </summary>
public sealed class LoyaltyPointsService(IAppDbContext ctx)
{
    public async Task AwardForPaymentAsync(int patientId, PaymentEntity payment, CancellationToken ct)
    {
        var account = await FindAccountAsync(patientId, ct);

        var points = (int)Math.Floor(payment.AmountBam);

        account.PointsBalance += points;
        account.LifetimePoints += points;
        payment.PointsAwarded = points;

        var tiers = await ctx.LoyaltyTiers.AsNoTracking().ToListAsync(ct);
        account.TierId = LoyaltyTierResolver.Resolve(tiers, account.LifetimePoints).Id;
    }

    public async Task ReverseForRefundAsync(int patientId, PaymentEntity payment, PaymentEntity refund, CancellationToken ct)
    {
        var account = await FindAccountAsync(patientId, ct);

        var tiers = await ctx.LoyaltyTiers.AsNoTracking().ToListAsync(ct);
        var removed = LoyaltyPointsReversal.Reverse(account, payment.PointsAwarded, tiers);

        // Negative, so the refund row shows the points went back
        refund.PointsAwarded = -removed;
    }

    // Tracked, because the points and the tier are changed
    private async Task<LoyaltyAccountEntity> FindAccountAsync(int patientId, CancellationToken ct)
    {
        return await ctx.LoyaltyAccounts
            .FirstOrDefaultAsync(x => x.PatientId == patientId, ct)
            ?? throw new MarketConflictException("Loyalty racun pacijenta nije pronaden.");
    }
}