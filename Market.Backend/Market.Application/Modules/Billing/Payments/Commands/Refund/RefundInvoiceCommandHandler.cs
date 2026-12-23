using Market.Application.Modules.Loyalty.Common;
using Market.Domain.Entities.Billing;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Payments.Commands.Refund;

public sealed class RefundInvoiceCommandHandler(IAppDbContext ctx, TimeProvider timeProvider,
    LoyaltyPointsService loyaltyPointsService, IStripeGateway stripeGateway) : IRequestHandler<RefundInvoiceCommand>
{
    public async Task Handle(RefundInvoiceCommand request, CancellationToken ct)
    {
        var invoice = await ctx.Invoices
            .Include(x => x.Appointment)
            .Include(x => x.Payments)
            .FirstOrDefaultAsync(x => x.Id == request.InvoiceId, ct)
            ?? throw new MarketNotFoundException("Racun nije pronaden.");

        if (invoice.Status != InvoiceStatus.Paid)
            throw new MarketConflictException("Povrat je moguc samo za placen racun.");

        var payment = invoice.Payments.FirstOrDefault(x => x.Type == PaymentType.Payment)
            ?? throw new MarketConflictException("Placanje racuna nije pronadeno");

        var refund = new PaymentEntity
        {
            Type = PaymentType.Refund,
            CurrencyCode = payment.CurrencyCode,
            Amount = payment.Amount,
            AmountBam = payment.AmountBam,
            RateToBam = payment.RateToBam,
            RateValidFromUtc = payment.RateValidFromUtc,
            Provider = payment.Provider,
            PaidAtUtc = timeProvider.GetUtcNow().UtcDateTime
        };

        invoice.Payments.Add(refund);
        invoice.Status = InvoiceStatus.Refunded;

        await loyaltyPointsService.ReverseForRefundAsync(invoice.Appointment.PatientId, payment, refund, ct);

        if(payment.Provider == PaymentProvider.Stripe)
        {
            var sessionId = payment.ProviderReference
                ?? throw new MarketConflictException("Placanje karticom nema Stripe referencu");

            refund.ProviderReference = await stripeGateway.RefundAsync(invoice.Id, sessionId, ct);
        }

        try
        {
            await ctx.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // The patient's points were changed at the same moment. Repeating is safe:
            // Stripe recognizes the same refund and does not return the money twice.
            throw new MarketConflictException("Podaci su upravo promijenjeni. Ponovite povrat.");
        }
        catch (DbUpdateException)
        {
            throw new MarketConflictException("Racun je vec vracen.");
        }
    }
}
