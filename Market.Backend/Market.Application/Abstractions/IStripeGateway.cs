using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Abstractions;

/// <summary>
/// Card payment through Stripe Checkout (hosted payment page, test mode).
/// Implemented with Stripe.net in Market.Infrastructure; replaced by a fake in integration tests.
/// Amounts are in the currency itself (25.56 EUR); the implementation converts them to minor units.
/// </summary>
public interface IStripeGateway
{
    /// <summary>
    /// Creates a Checkout Session for one invoice. The invoice id is saved in the session's metadata.
    /// </summary>
    Task<StripeCheckoutSession> CreateCheckoutSessionAsync(
        int invoiceId,
        decimal amount,
        string currencyCode,
        string successUrl,
        string cancelUrl,
        CancellationToken ct);

    /// <summary>Reads a Checkout Session from Stripe.</summary>
    /// <returns>null when Stripe does not know the session id.</returns>
    Task<StripeSessionInfo?> GetSessionAsync(string sessionId, CancellationToken ct);

    /// <summary>Closes an open Checkout Session, so nobody can pay it any more.</summary>
    Task ExpireSessionAsync(string sessionId, CancellationToken ct);

    /// <summary>
    /// Refunds the full amount paid in a Checkout Session.
    /// Asking twice for the same invoice gives the same refund (no second refund).
    /// </summary>
    /// <returns>Stripe id of the refund, e.g. "re_...".</returns>
    Task<string> RefundAsync(int invoiceId, string sessionId, CancellationToken ct);
}

/// <param name="SessionId">Stripe id of the session, e.g. "cs_test_...".</param>
/// <param name="Url">Address of the Stripe payment page.</param>
public sealed record StripeCheckoutSession(string SessionId, string Url);

/// <param name="IsPaid">True when Stripe says the session is paid.</param>
/// <param name="IsOpen">True while the patient can still pay the session (not paid and not expired).</param>
/// <param name="Url">Address of the payment page; null when the session is no longer open.</param>
/// <param name="InvoiceId">Invoice id from the session's metadata; null when missing.</param>
/// <param name="Amount">Total of the session in the currency (2556 minor units -> 25.56).</param>
/// <param name="CurrencyCode">Currency code, upper case ("EUR").</param>
public sealed record StripeSessionInfo(
    bool IsPaid, bool IsOpen, string? Url, int? InvoiceId, decimal Amount, string CurrencyCode);
