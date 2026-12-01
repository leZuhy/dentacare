using Market.Domain.Entities.Billing;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Payments.Commands.Pay;

public sealed class PayInvoiceCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser,
    ICurrencyConverter currencyConverter, TimeProvider timeProvider) : IRequestHandler<PayInvoiceCommand, int>
{

    private const string InvoiceCurrencyCode = "BAM";

    public async Task<int> Handle(PayInvoiceCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        //    Invoice of the patient's own appointment (IDOR in the query).
        //    Somebody else's invoice, a missing appointment and an appointment without an invoice give the same 404.
        //    Tracked (no AsNoTracking), because the invoice is changed below.
        var invoice = await ctx.Invoices
            .Where(x => x.AppointmentId == request.AppointmentId && x.Appointment.Patient.UserId == userId)
            .FirstOrDefaultAsync(ct)
            ?? throw new MarketNotFoundException("Racun nije pronaden.");


        if (invoice.Status != InvoiceStatus.Unpaid)
            throw new MarketConflictException("Racun je vec placen ili otkazan.");

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var conversion = await currencyConverter.ConvertAsync(
            invoice.TotalBam, InvoiceCurrencyCode, request.CurrencyCode, nowUtc, ct);

        var payment = new PaymentEntity
        {
            Type = PaymentType.Payment,
            CurrencyCode = conversion.To,
            Amount = conversion.ConvertedAmount,
            AmountBam = invoice.TotalBam,
            RateToBam = conversion.ToRateToBase,
            // BAM has no rate, so it has no "valid from" date either
            RateValidFromUtc = conversion.From == conversion.To ? null : conversion.RateDateUtc,
            Provider = PaymentProvider.Simulated,
            PaidAtUtc = nowUtc
        };

        invoice.Payments.Add(payment);
        invoice.Status = InvoiceStatus.Paid;

        try
        {
            await ctx.SaveChangesAsync(ct);

        }
        catch (DbUpdateException)
        {
            throw new MarketConflictException("Greska prilikom placanja racuna.");
        }

        return payment.Id;
    }
}
