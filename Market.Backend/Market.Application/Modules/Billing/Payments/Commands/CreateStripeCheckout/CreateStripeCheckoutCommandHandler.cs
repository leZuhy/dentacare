using Market.Domain.Entities.Billing;
using Market.Shared.Options;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Payments.Commands.CreateStripeCheckout;

public sealed class CreateStripeCheckoutCommandHandler(IAppDbContext ctx,IAppCurrentUser currentUser,
    IStripeGateway stripeGateway, IOptions<StripeOptions> stripeOptions)
    :IRequestHandler<CreateStripeCheckoutCommand, CreateStripeCheckoutCommandDto>
{
    public async Task<CreateStripeCheckoutCommandDto> Handle(CreateStripeCheckoutCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        var invoice = await ctx.Invoices
            .AsNoTracking()
            .Where(x => x.AppointmentId == request.AppointmentId && x.Appointment.Patient.UserId == userId)
            .Select(x => new { x.Id, x.Status, x.AmountInCurrency, x.CurrencyCode })
            .FirstOrDefaultAsync(ct) ?? throw new MarketNotFoundException("Racun nije pronaden.");

        if (invoice.Status != InvoiceStatus.Unpaid)
            throw new MarketConflictException("Racun je vec placen.");

        var appointmentId = request.AppointmentId.ToString();
        var options = stripeOptions.Value;

        // Amount and currency locked on the invoice (#23); the invoice id goes into the session's metadata
        var session = await stripeGateway.CreateCheckoutSessionAsync(
            invoice.Id,
            invoice.AmountInCurrency,
            invoice.CurrencyCode,
            options.SuccessUrl.Replace(StripeOptions.AppointmentIdPlaceholder, appointmentId),
            options.CancelUrl.Replace(StripeOptions.AppointmentIdPlaceholder, appointmentId),
            ct);


        return new CreateStripeCheckoutCommandDto { Url = session.Url };
    }
}
