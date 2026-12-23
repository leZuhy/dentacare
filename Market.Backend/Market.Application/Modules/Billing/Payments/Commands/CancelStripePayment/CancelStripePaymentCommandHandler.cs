using Market.Application.Modules.Billing.Payments.Common;
using Market.Domain.Entities.Billing;

namespace Market.Application.Modules.Billing.Payments.Commands.CancelStripePayment;

public sealed class CancelStripePaymentCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser,
    IStripeGateway stripeGateway, StripePaymentService stripePaymentService)
    : IRequestHandler<CancelStripePaymentCommand, StripePaymentStateDto>
{
    public async Task<StripePaymentStateDto> Handle(CancelStripePaymentCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Invoice of the patient's own appointment (IDOR in the query)
        var invoice = await ctx.Invoices
            .Include(x => x.Appointment)
            .Where(x => x.AppointmentId == request.AppointmentId && x.Appointment.Patient.UserId == userId)
            .FirstOrDefaultAsync(ct)
            ?? throw new MarketNotFoundException("Račun nije pronađen.");

        if (invoice.Status != InvoiceStatus.Unpaid)
            throw new MarketConflictException("Račun je već plaćen.");

        // The patient may have paid before giving up: then the payment is saved and the state is Paid
        var check = await stripePaymentService.CheckAsync(invoice, ct);

        if (check.State != StripeSessionState.Open)
            return new StripePaymentStateDto { State = check.State };

        // The session id stays on the invoice: Stripe now says it is expired
        await stripeGateway.ExpireSessionAsync(invoice.StripeSessionId!, ct);

        return new StripePaymentStateDto { State = StripeSessionState.None };
    }
}
