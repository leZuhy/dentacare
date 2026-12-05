using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Payments.Commands.CreateStripeCheckout;

/// <summary>
/// The logged-in patient starts a card payment (Stripe Checkout) for the unpaid invoice of one of their own appointments.
/// The session is made for the amount and currency locked on the invoice (#23). No body.
/// </summary>
public sealed class CreateStripeCheckoutCommand : IRequest<CreateStripeCheckoutCommandDto>
{
    public int AppointmentId { get; init; }
}
