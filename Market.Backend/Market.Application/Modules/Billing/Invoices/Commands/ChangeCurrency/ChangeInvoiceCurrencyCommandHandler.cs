using Market.Domain.Entities.Billing;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Invoices.Commands.ChangeCurrency;

public sealed class ChangeInvoiceCurrencyCommandHandler(IAppCurrentUser currentUser, IAppDbContext ctx,
    ICurrencyConverter currencyConverter, TimeProvider timeProvider) : IRequestHandler<ChangeInvoiceCurrencyCommand>
{
    public async Task Handle(ChangeInvoiceCurrencyCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen");

        // Invoice of the patient's own appointment (IDOR in the query). Tracked, because it is changed below.
        var invoice = await ctx.Invoices
            .Where(x => x.AppointmentId == request.AppointmentId && x.Appointment.Patient.UserId == userId)
            .FirstOrDefaultAsync(ct)
            ?? throw new MarketNotFoundException("Racun nije pronaden.");

        if (invoice.Status != InvoiceStatus.Unpaid)
            throw new MarketConflictException("Valuta se moze promijeniti samo na neplacenom racunu.");


        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var conversion = await currencyConverter.ConvertAsync(
            invoice.TotalBam, InvoiceEntity.BaseCurrencyCode, request.CurrencyCode, nowUtc, ct);

        invoice.CurrencyCode = conversion.To;
        invoice.AmountInCurrency = conversion.ConvertedAmount;
        invoice.RateToBam = conversion.ToRateToBase;
        // BAM has no rate, so it has no "valid from" date either
        invoice.RateValidFromUtc = conversion.From == conversion.To ? null : conversion.RateDateUtc;
        invoice.CurrencyChangedAtUtc = nowUtc;

        await ctx.SaveChangesAsync(ct);
    }
}
