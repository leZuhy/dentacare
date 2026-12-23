using Market.Application.Modules.Billing.Payments.Common;
using Market.Domain.Entities.Billing;
using Market.Shared.Options;
using Microsoft.Extensions.Options;

namespace Market.Application.Modules.Billing.Payments.Commands.CreateStripeCheckout;

public sealed class CreateStripeCheckoutCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser,
    IStripeGateway stripeGateway, StripePaymentService stripePaymentService, IOptions<StripeOptions> stripeOptions)
    : IRequestHandler<CreateStripeCheckoutCommand, CreateStripeCheckoutCommandDto>
{
    public async Task<CreateStripeCheckoutCommandDto> Handle(CreateStripeCheckoutCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Invoice of the patient's own appointment (IDOR in the query). Tracked, because the session id is saved below.
        var invoice = await ctx.Invoices
            .Include(x => x.Appointment)
            .Where(x => x.AppointmentId == request.AppointmentId && x.Appointment.Patient.UserId == userId)
            .FirstOrDefaultAsync(ct)
            ?? throw new MarketNotFoundException("Račun nije pronađen.");

        if (invoice.Status != InvoiceStatus.Unpaid)
            throw new MarketConflictException("Račun je već plaćen.");

        // An open session is continued, not replaced: two open sessions could both be paid
        var check = await stripePaymentService.CheckAsync(invoice, ct);

        if (check.State == StripeSessionState.Paid)
            throw new MarketConflictException("Račun je već plaćen karticom.");

        if (check.State == StripeSessionState.Open)
            return new CreateStripeCheckoutCommandDto
            {
                Url = check.Url ?? throw new MarketConflictException("Plaćanje karticom se obrađuje. Pokušajte malo kasnije.")
            };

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

        invoice.StripeSessionId = session.SessionId;
        invoice.Version = Guid.NewGuid();

        try
        {
            await ctx.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another tab changed the invoice. The new session is never shown to the patient, so it cannot be paid.
            throw new MarketConflictException("Račun je upravo promijenjen. Pokušajte ponovo.");
        }

        return new CreateStripeCheckoutCommandDto { Url = session.Url };
    }
}
