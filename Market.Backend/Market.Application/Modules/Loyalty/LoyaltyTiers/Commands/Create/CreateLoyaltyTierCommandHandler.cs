using Market.Application.Modules.Loyalty.Common;
using Market.Domain.Entities.Loyalty;

namespace Market.Application.Modules.Loyalty.LoyaltyTiers.Commands.Create;

public sealed class CreateLoyaltyTierCommandHandler(IAppDbContext ctx, LoyaltyPointsService loyaltyPointsService)
    : IRequestHandler<CreateLoyaltyTierCommand, int>
{
    public async Task<int> Handle(CreateLoyaltyTierCommand request, CancellationToken ct)
    {
        var tier = new LoyaltyTierEntity
        {
            Name = request.Name.Trim(),
            MinPoints = request.MinPoints,
            DiscountPercent = request.DiscountPercent
        };

        // The new tier is not in the database yet, so it is added to the list by hand
        var tiers = await ctx.LoyaltyTiers.ToListAsync(ct);
        tiers.Add(tier);

        ctx.LoyaltyTiers.Add(tier);
        await loyaltyPointsService.RecalculateTiersAsync(tiers, ct);

        try
        {
            // The tier and the patients on it are saved together
            await ctx.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // A payment or refund changed a patient's points at the same moment
            throw new MarketConflictException("Bodovi nekog pacijenta su upravo promijenjeni. Pokušajte ponovo.");
        }

        return tier.Id;
    }
}
