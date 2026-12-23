using Market.Application.Modules.Billing.Payments.Common;
using Market.Domain.Entities.Billing;

namespace Market.Application.Modules.Billing.Payments.Commands.ConfirmStripePayment;

public sealed class ConfirmStripePaymentCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser,
    StripePaymentService stripePaymentService)
    : IRequestHandler<ConfirmStripePaymentCommand, StripePaymentStateDto>
{
    public async Task<StripePaymentStateDto> Handle(ConfirmStripePaymentCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Invoice of the patient's own appointment (IDOR in the query)
        var invoice = await ctx.Invoices
            .Include(x => x.Appointment)
            .Include(x => x.Payments)
            .Where(x => x.AppointmentId == request.AppointmentId && x.Appointment.Patient.UserId == userId)
            .FirstOrDefaultAsync(ct)
            ?? throw new MarketNotFoundException("Račun nije pronađen.");

        if (invoice.Status != InvoiceStatus.Unpaid)
        {
            // Repeated confirm (refreshed page): the payment of this session is already saved
            var isPaidByCard = invoice.Payments.Any(x =>
                x.Type == PaymentType.Payment && x.Provider == PaymentProvider.Stripe);

            return isPaidByCard
                ? new StripePaymentStateDto { State = StripeSessionState.Paid }
                : throw new MarketConflictException("Račun je već plaćen.");
        }

        var check = await stripePaymentService.CheckAsync(invoice, ct);

        return new StripePaymentStateDto { State = check.State };
    }
}
