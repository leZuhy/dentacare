using Market.Application.Modules.Billing.Payments.Common;

namespace Market.Application.Modules.Billing.Payments.Commands.CancelStripePayment;

/// <summary>
/// The logged-in patient gives up the started card payment of their own invoice.
/// The session is closed on Stripe, so the currency can be changed and the invoice paid in another way. No body.
/// </summary>
public sealed class CancelStripePaymentCommand : IRequest<StripePaymentStateDto>
{
    public int AppointmentId { get; init; }
}
