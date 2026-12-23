using Market.Application.Modules.Billing.Payments.Common;
using Market.Domain.Entities.Billing;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Invoices.Commands.ChangeCurrency;

public sealed class ChangeInvoiceCurrencyCommandHandler(IAppCurrentUser currentUser, IAppDbContext ctx,
    ICurrencyConverter currencyConverter, TimeProvider timeProvider,
    StripePaymentService stripePaymentService) : IRequestHandler<ChangeInvoiceCurrencyCommand>
{
    public async Task Handle(ChangeInvoiceCurrencyCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen");

        // Invoice of the patient's own appointment (IDOR in the query). Tracked, because it is changed below.
        var invoice = await ctx.Invoices
            .Include(x => x.Appointment)
            .Where(x => x.AppointmentId == request.AppointmentId && x.Appointment.Patient.UserId == userId)
            .FirstOrDefaultAsync(ct)
            ?? throw new MarketNotFoundException("Racun nije pronaden.");

        if (invoice.Status != InvoiceStatus.Unpaid)
            throw new MarketConflictException("Valuta se moze promijeniti samo na neplacenom racunu.");

        // The open Stripe page has the old amount and currency
        await stripePaymentService.EnsureNoCardPaymentAsync(invoice, ct);


        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var conversion = await currencyConverter.ConvertAsync(
            invoice.TotalBam, InvoiceEntity.BaseCurrencyCode, request.CurrencyCode, nowUtc, ct);

        invoice.CurrencyCode = conversion.To;
        invoice.AmountInCurrency = conversion.ConvertedAmount;
        invoice.RateToBam = conversion.ToRateToBase;
        // BAM has no rate, so it has no "valid from" date either
        invoice.RateValidFromUtc = conversion.From == conversion.To ? null : conversion.RateDateUtc;
        invoice.CurrencyChangedAtUtc = nowUtc;
        invoice.Version = Guid.NewGuid();

        try
        {
            await ctx.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // The invoice was paid or a card payment was started at the same moment (another tab)
            throw new MarketConflictException("Račun je upravo promijenjen. Osvježite stranicu.");
        }
    }
}
