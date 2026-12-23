using Market.Application.Modules.Billing.Payments.Common;
using Market.Application.Modules.Loyalty.Common;
using Market.Domain.Entities.Billing;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Payments.Commands.Pay;

public sealed class PayInvoiceCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser,
    TimeProvider timeProvider, LoyaltyPointsService loyaltyPointsService,
    StripePaymentService stripePaymentService) : IRequestHandler<PayInvoiceCommand, int>
{
    public async Task<int> Handle(PayInvoiceCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        //    Invoice of the patient's own appointment (IDOR in the query).
        //    Somebody else's invoice, a missing appointment and an appointment without an invoice give the same 404.
        //    Tracked (no AsNoTracking), because the invoice is changed below.
        var invoice = await ctx.Invoices
            .Include(x => x.Appointment)
            .Where(x => x.AppointmentId == request.AppointmentId && x.Appointment.Patient.UserId == userId)
            .FirstOrDefaultAsync(ct)
            ?? throw new MarketNotFoundException("Racun nije pronaden.");

        if (invoice.Status != InvoiceStatus.Unpaid)
            throw new MarketConflictException("Racun je vec placen ili otkazan.");

        // While the Stripe page can still take the money, the invoice must not be paid in another way
        await stripePaymentService.EnsureNoCardPaymentAsync(invoice, ct);

        // The currency in the body confirms what the patient saw.
        // If it was changed in the meantime (e.g. in another tab), the patient must see the new amount first.
        if (!string.Equals(request.CurrencyCode.Trim(), invoice.CurrencyCode, StringComparison.OrdinalIgnoreCase))
            throw new MarketConflictException("Valuta je promijenjena, osvježite račun.");

        // Amount and rate are copied from the invoice, where they were locked (#23)
        var payment = new PaymentEntity
        {
            Type = PaymentType.Payment,
            CurrencyCode = invoice.CurrencyCode,
            Amount = invoice.AmountInCurrency,
            AmountBam = invoice.TotalBam,
            RateToBam = invoice.RateToBam,
            RateValidFromUtc = invoice.RateValidFromUtc,
            Provider = PaymentProvider.Simulated,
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
        catch (DbUpdateConcurrencyException)
        {
            // The invoice or the patient's points were changed at the same moment (another tab)
            throw new MarketConflictException("Podaci su upravo promijenjeni u drugom prozoru. Pokušajte ponovo.");
        }
        catch (DbUpdateException)
        {
            throw new MarketConflictException("Greska prilikom placanja racuna.");
        }

        return payment.Id;
    }
}
