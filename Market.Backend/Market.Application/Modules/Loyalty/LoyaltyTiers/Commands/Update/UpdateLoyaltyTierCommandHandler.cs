using Market.Application.Modules.Loyalty.Common;

namespace Market.Application.Modules.Loyalty.LoyaltyTiers.Commands.Update;

public sealed class UpdateLoyaltyTierCommandHandler(IAppDbContext ctx, LoyaltyPointsService loyaltyPointsService)
    : IRequestHandler<UpdateLoyaltyTierCommand, Unit>
{
    public async Task<Unit> Handle(UpdateLoyaltyTierCommand request, CancellationToken ct)
    {
        var tier = await ctx.LoyaltyTiers
            .FirstOrDefaultAsync(x => x.Id == request.Id, ct);

        if(tier is null)
            throw new MarketNotFoundException($"Nivo lojalnosti s Id-em {request.Id} nije pronađen");

        var thresholdChanged = tier.MinPoints != request.MinPoints;

        tier.Name = request.Name.Trim();
        tier.MinPoints = request.MinPoints;
        tier.DiscountPercent = request.DiscountPercent;

        // Name and discount do not move patients between tiers, the threshold does
        if (thresholdChanged)
        {
            // Tracked (no AsNoTracking), so the list has the new threshold set above
            var tiers = await ctx.LoyaltyTiers.ToListAsync(ct);
            await loyaltyPointsService.RecalculateTiersAsync(tiers, ct);
        }

        try
        {
            await ctx.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // A payment or refund changed a patient's points at the same moment
            throw new MarketConflictException("Bodovi nekog pacijenta su upravo promijenjeni. Pokušajte ponovo.");
        }

        return Unit.Value;
    }
}
