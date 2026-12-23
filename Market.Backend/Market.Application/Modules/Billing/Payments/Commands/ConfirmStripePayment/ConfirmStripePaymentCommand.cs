using Market.Application.Modules.Billing.Payments.Common;

namespace Market.Application.Modules.Billing.Payments.Commands.ConfirmStripePayment;

/// <summary>
/// The server asks Stripe about the card payment of the logged-in patient's invoice
/// and saves the payment if it is paid. No body: the session id is saved on the invoice.
/// </summary>
public sealed class ConfirmStripePaymentCommand : IRequest<StripePaymentStateDto>
{
    public int AppointmentId { get; init; }
}
