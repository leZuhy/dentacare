using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Domain.Entities.Billing;
/// <summary>
/// Who processed the payment. Simulated = no real money; Stripe comes in a separate issue.
/// </summary>
public enum PaymentProvider
{
    Simulated = 1,
    Stripe = 2
}
