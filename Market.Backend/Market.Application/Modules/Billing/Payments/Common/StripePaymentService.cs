using Market.Application.Modules.Loyalty.Common;
using Market.Domain.Entities.Billing;

namespace Market.Application.Modules.Billing.Payments.Common;

/// <param name="Url">Address of the payment page; only for an open session.</param>
public sealed record StripeSessionCheck(StripeSessionState State, string? Url = null);

/// <summary>
/// Asks Stripe about the card session of an invoice and saves the payment if it is paid.
/// Used wherever an open or paid session matters: confirm, checkout, cancel, currency change and simulated payment.
/// The invoice must be tracked, unpaid and loaded with its Appointment.
/// </summary>
public sealed class StripePaymentService(IAppDbContext ctx, IStripeGateway stripeGateway,
    TimeProvider timeProvider, LoyaltyPointsService loyaltyPointsService)
{
    public async Task<StripeSessionCheck> CheckAsync(InvoiceEntity invoice, CancellationToken ct)
    {
        if (invoice.StripeSessionId is null)
            return new StripeSessionCheck(StripeSessionState.None);

        var session = await stripeGateway.GetSessionAsync(invoice.StripeSessionId, ct);

        if (session is { IsPaid: true })
        {
            await SavePaymentAsync(invoice, session, ct);
            return new StripeSessionCheck(StripeSessionState.Paid);
        }

        return session is { IsOpen: true }
            ? new StripeSessionCheck(StripeSessionState.Open, session.Url)
            : new StripeSessionCheck(StripeSessionState.None);
    }

    /// <summary>409 while the card payment is open, or when it turns out to be paid already.</summary>
    public async Task EnsureNoCardPaymentAsync(InvoiceEntity invoice, CancellationToken ct)
    {
        var check = await CheckAsync(invoice, ct);

        if (check.State == StripeSessionState.Open)
            throw new MarketConflictException("Plaćanje karticom je u toku. Nastavite ga ili odustanite od njega.");

        if (check.State == StripeSessionState.Paid)
            throw new MarketConflictException("Račun je već plaćen karticom.");
    }

    private async Task SavePaymentAsync(InvoiceEntity invoice, StripeSessionInfo session, CancellationToken ct)
    {
        if (session.InvoiceId != invoice.Id
            || session.Amount != invoice.AmountInCurrency
            || !string.Equals(session.CurrencyCode, invoice.CurrencyCode, StringComparison.OrdinalIgnoreCase))
            throw new MarketConflictException("Plaćanje karticom ne odgovara računu.");

        // Amount and rate are copied from the invoice, where they were locked (#23)
        var payment = new PaymentEntity
        {
            Type = PaymentType.Payment,
            CurrencyCode = invoice.CurrencyCode,
            Amount = invoice.AmountInCurrency,
            AmountBam = invoice.TotalBam,
            RateToBam = invoice.RateToBam,
            RateValidFromUtc = invoice.RateValidFromUtc,
            Provider = PaymentProvider.Stripe,
            ProviderReference = invoice.StripeSessionId,
            PaidAtUtc = timeProvider.GetUtcNow().UtcDateTime
        };

        invoice.Payments.Add(payment);
        invoice.Status = InvoiceStatus.Paid;
        invoice.Version = Guid.NewGuid();

        await loyaltyPointsService.AwardForPaymentAsync(invoice.Appointment.PatientId, payment, ct);

        try
        {
            await ctx.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // The same payment was just saved, or the patient's points were changed at the same moment.
            // Nothing is lost: the next check asks Stripe again.
            throw new MarketConflictException("Podaci su upravo promijenjeni. Osvježite stranicu.");
        }
    }
}
