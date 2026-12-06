using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using System.Collections.Concurrent;

namespace Market.Tests;

/// <summary>
/// <see cref="IStripeGateway"/> for integration tests: nothing goes to Stripe, sessions are kept in memory.
/// A test "pays" a session with <see cref="MarkPaid"/>. Registered by <see cref="CustomWebApplicationFactory{TProgram}"/>.
/// </summary>
public sealed class FakeStripeGateway : IStripeGateway
{
    private const string UrlPrefix = "https://checkout.stripe.test/";

    private readonly ConcurrentDictionary<string, FakeStripeSession> _sessions = new();

    public Task<StripeCheckoutSession> CreateCheckoutSessionAsync(
        int invoiceId, decimal amount, string currencyCode, string successUrl, string cancelUrl, CancellationToken ct)
    {
        var sessionId = $"cs_test_{Guid.NewGuid():N}";
        _sessions[sessionId] = new FakeStripeSession(
            invoiceId, amount, currencyCode.ToUpperInvariant(), successUrl, cancelUrl, IsPaid: false);

        return Task.FromResult(new StripeCheckoutSession(sessionId, UrlPrefix + sessionId));
    }

    public Task<StripeSessionInfo?> GetSessionAsync(string sessionId, CancellationToken ct)
    {
        StripeSessionInfo? info = _sessions.TryGetValue(sessionId, out var session)
            ? new StripeSessionInfo(session.IsPaid, session.InvoiceId, session.Amount, session.CurrencyCode)
            : null;

        return Task.FromResult(info);
    }

    public Task<string> RefundAsync(int invoiceId, string sessionId, CancellationToken ct)
    {
        if (!_sessions.TryGetValue(sessionId, out var session) || !session.IsPaid || session.RefundFails)
            throw new MarketConflictException("Povrat karticom trenutno nije moguc.");

        // Same answer for a repeated request, like Stripe's idempotency key
        if (session.RefundId is not null)
            return Task.FromResult(session.RefundId);

        var refundId = $"re_test_{Guid.NewGuid():N}";
        _sessions[sessionId] = session with { RefundId = refundId };

        return Task.FromResult(refundId);
    }

    /// <summary>Session id from the url returned by checkout (the fake url ends with it).</summary>
    public static string SessionIdFromUrl(string url) => url[UrlPrefix.Length..];

    /// <summary>The session as it was created, e.g. to check its amount or success url.</summary>
    public FakeStripeSession Get(string sessionId) => _sessions[sessionId];

    /// <summary>The patient paid on the Stripe page.</summary>
    public void MarkPaid(string sessionId) => _sessions[sessionId] = _sessions[sessionId] with { IsPaid = true };

    /// <summary>Stripe will refuse the refund of this session.</summary>
    public void FailRefund(string sessionId) => _sessions[sessionId] = _sessions[sessionId] with { RefundFails = true };
}

public sealed record FakeStripeSession(
    int InvoiceId, decimal Amount, string CurrencyCode, string SuccessUrl, string CancelUrl, bool IsPaid,
    bool RefundFails = false, string? RefundId = null);