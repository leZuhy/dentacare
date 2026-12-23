namespace Market.Application.Modules.Billing.Payments.Common;

/// <summary>State of the card payment of one invoice.</summary>
public enum StripeSessionState
{
    /// <summary>Card payment was not started, or its session expired or was closed.</summary>
    None = 1,

    /// <summary>The patient can still pay on the Stripe page.</summary>
    Open = 2,

    /// <summary>Paid, and the payment is saved.</summary>
    Paid = 3
}
