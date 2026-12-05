using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Payments.Commands.ConfirmStripePayment;

/// <summary>
/// The logged-in patient confirms a card payment after returning from Stripe.
/// The server asks Stripe about the session and records the payment only if Stripe says it is paid.
/// Body: { "sessionId": "cs_test_..." }
/// </summary>
public sealed class ConfirmStripePaymentCommand : IRequest<int>
{
    [JsonIgnore]
    public int AppointmentId { get; set; }
    public string SessionId { get; init; } = string.Empty;
}
