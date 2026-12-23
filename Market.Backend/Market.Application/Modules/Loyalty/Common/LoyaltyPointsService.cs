using Market.Domain.Entities.Billing;
using Market.Domain.Entities.Loyalty;

namespace Market.Application.Modules.Loyalty.Common;

/// <summary>
/// Awards loyalty points for a payment (1 point per paid KM) and takes them back on a refund.
/// Also moves patients to the right tier.
/// Does not save: the caller saves everything with one SaveChangesAsync.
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
        account.Version = Guid.NewGuid();
    }

    public async Task ReverseForRefundAsync(int patientId, PaymentEntity payment, PaymentEntity refund, CancellationToken ct)
    {
        var account = await FindAccountAsync(patientId, ct);

        var tiers = await ctx.LoyaltyTiers.AsNoTracking().ToListAsync(ct);
        var removed = LoyaltyPointsReversal.Reverse(account, payment.PointsAwarded, tiers);
        account.Version = Guid.NewGuid();

        // Negative, so the refund row shows the points went back
        refund.PointsAwarded = -removed;
    }

    /// <summary>
    /// Puts every patient on the tier for their points. Called when a tier is added or its threshold is changed.
    /// </summary>
    /// <param name="tiers">All tiers as they will be after saving, including a new one.</param>
    public async Task RecalculateTiersAsync(IReadOnlyCollection<LoyaltyTierEntity> tiers, CancellationToken ct)
    {
        var accounts = await ctx.LoyaltyAccounts.ToListAsync(ct);

        foreach (var account in accounts)
        {
            // Tier and not TierId: a new tier gets its Id only when it is saved
            account.Tier = LoyaltyTierResolver.Resolve(tiers, account.LifetimePoints);

            // For every account, so a payment that is using the old thresholds right now is not saved
            account.Version = Guid.NewGuid();
        }
    }

    // Tracked, because the points and the tier are changed
    private async Task<LoyaltyAccountEntity> FindAccountAsync(int patientId, CancellationToken ct)
    {
        return await ctx.LoyaltyAccounts
            .FirstOrDefaultAsync(x => x.PatientId == patientId, ct)
            ?? throw new MarketConflictException("Loyalty racun pacijenta nije pronaden.");
    }
}