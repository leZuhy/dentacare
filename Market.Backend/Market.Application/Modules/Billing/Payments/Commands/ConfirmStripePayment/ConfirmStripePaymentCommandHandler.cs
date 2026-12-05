using Market.Application.Modules.Loyalty.Common;
using Market.Domain.Entities.Billing;

namespace Market.Application.Modules.Billing.Payments.Commands.ConfirmStripePayment;

public sealed class ConfirmStripePaymentCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser,
    IStripeGateway stripeGateway, TimeProvider timeProvider, LoyaltyPointsService loyaltyPointsService)
    :IRequestHandler<ConfirmStripePaymentCommand,int>
{
    public async Task<int> Handle(ConfirmStripePaymentCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen");
        var sessionId = request.SessionId.Trim();


        var invoice = await ctx.Invoices
            .Include(x => x.Appointment)
            .Include(x => x.Payments)
            .Where(x => x.AppointmentId == request.AppointmentId && x.Appointment.Patient.UserId == userId)
            .FirstOrDefaultAsync(ct)
            ?? throw new MarketNotFoundException("Racun nije pronaden.");

        if(invoice.Status != InvoiceStatus.Unpaid)
        {
            var existing = invoice.Payments
                .FirstOrDefault(x => x.Type == PaymentType.Payment && x.ProviderReference == sessionId);

            return existing?.Id ?? throw new MarketConflictException("Racun je vec placen");
        }

        var session = await stripeGateway.GetSessionAsync(sessionId, ct);

        if (session is null || !session.IsPaid)
            throw new MarketConflictException("Placanje karticom nije zavrseno");

        if (session.InvoiceId != invoice.Id
            || session.Amount != invoice.AmountInCurrency
            || !string.Equals(session.CurrencyCode, invoice.CurrencyCode, StringComparison.OrdinalIgnoreCase))
            throw new MarketConflictException("Placanje ne odgovara racunu.");

        var payment = new PaymentEntity
        {
            Type = PaymentType.Payment,
            CurrencyCode = invoice.CurrencyCode,
            Amount = invoice.AmountInCurrency,
            AmountBam = invoice.TotalBam,
            RateToBam = invoice.RateToBam,
            RateValidFromUtc = invoice.RateValidFromUtc,
            Provider = PaymentProvider.Stripe,
            ProviderReference = sessionId,
            PaidAtUtc = timeProvider.GetUtcNow().UtcDateTime
        };

        invoice.Payments.Add(payment);
        invoice.Status = InvoiceStatus.Paid;

        await loyaltyPointsService.AwardForPaymentAsync(invoice.Appointment.PatientId, payment, ct);

        try
        {
            await ctx.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new MarketConflictException("Racun je vec placen.");
        }

        return payment.Id;
    }
}
