using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Payments.Commands.CreateStripeCheckout;

/// <summary>Address of the Stripe payment page; the frontend sends the browser there.</summary>

public sealed class CreateStripeCheckoutCommandDto
{
    public required string Url { get; init; }
}
