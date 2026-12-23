using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Billing.Payments;
using Market.Shared.Options;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Infrastructure.Payments;

/// <summary>
/// IStripeGateway with Stripe.net (Stripe Checkout, test mode). The key comes from "Stripe:SecretKey" (user-secrets).
/// </summary>
public sealed class StripeGateway(IOptions<StripeOptions> options) : IStripeGateway
{
    private const string RefundUnavailableMessage = "Povrat karticom trenutno nije moguc.";
    private const string InvoiceIdMetadataKey = "invoiceId";
    private const string PaidStatus = "paid";
    private const string ExpiredStatus = "expired";
    private const string UnavailableMessage = "Placanje karticom trenutno nije moguce.";

    private StripeClient? _client;

    // One client for the whole application, made on the first card payment
    private StripeClient Client => _client ??= CreateClient();

    public async Task<StripeCheckoutSession> CreateCheckoutSessionAsync(
        int invoiceId, decimal amount, string currencyCode, string successUrl, string cancelUrl, CancellationToken ct)
    {
        var sessionOptions = new SessionCreateOptions
        {
            Mode = "payment",
            SuccessUrl = successUrl,
            CancelUrl = cancelUrl,
            LineItems =
            [
                new SessionLineItemOptions
                {
                    Quantity = 1,
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        Currency = currencyCode.ToLowerInvariant(),
                        UnitAmount = MinorUnits.ToMinorUnits(amount),
                        ProductData = new SessionLineItemPriceDataProductDataOptions
                        {
                            Name = $"DentaCare racun #{invoiceId}"
                        }
                    }
                }
            ],
            Metadata = new Dictionary<string, string>
            {
                [InvoiceIdMetadataKey] = invoiceId.ToString()
            }
        };

        try
        {
            var session = await Client.V1.Checkout.Sessions.CreateAsync(sessionOptions, cancellationToken: ct);
            return new StripeCheckoutSession(session.Id, session.Url);
        }
        catch(StripeException)
        {
            throw new MarketConflictException(UnavailableMessage);
        }
    }

    public async Task<StripeSessionInfo?> GetSessionAsync(string sessionId,CancellationToken ct)
    {
        Session session;
        try
        {
            session = await Client.V1.Checkout.Sessions.GetAsync(sessionId, cancellationToken: ct);
        }
        catch (StripeException ex) when (ex.StripeError?.Code == "resource_missing")
        {
            return null;
        }
        catch (StripeException)
        {
            throw new MarketConflictException(UnavailableMessage);
        }

        int? invoiceId = session.Metadata.TryGetValue(InvoiceIdMetadataKey, out var value) && int.TryParse(value, out var id)
            ? id
            : null;

        var isPaid = session.PaymentStatus == PaidStatus;

        return new StripeSessionInfo(
            isPaid,
            !isPaid && session.Status != ExpiredStatus,
            session.Url,
            invoiceId,
            MinorUnits.FromMinorUnits(session.AmountTotal ?? 0),
            session.Currency.ToUpperInvariant());
    }

    public async Task ExpireSessionAsync(string sessionId, CancellationToken ct)
    {
        try
        {
            await Client.V1.Checkout.Sessions.ExpireAsync(sessionId, cancellationToken: ct);
        }
        catch (StripeException)
        {
            // Also when the patient paid a moment ago: a paid session cannot be closed
            throw new MarketConflictException(UnavailableMessage);
        }
    }

    public async Task<string> RefundAsync(int invoiceId, string sessionId, CancellationToken ct)
    {
        try
        {
            // The money of a Checkout Session is held by its PaymentIntent
            var session = await Client.V1.Checkout.Sessions.GetAsync(sessionId, cancellationToken: ct);
            if (string.IsNullOrEmpty(session.PaymentIntentId))
                throw new MarketConflictException(RefundUnavailableMessage);

            var refundOptions = new RefundCreateOptions { PaymentIntent = session.PaymentIntentId };

            // Same key for the same invoice: a repeated request returns the first refund
            var requestOptions = new RequestOptions { IdempotencyKey = $"refund-invoice-{invoiceId}" };

            var refund = await Client.V1.Refunds.CreateAsync(refundOptions, requestOptions, ct);
            if (refund.Status is "failed" or "canceled")
                throw new MarketConflictException(RefundUnavailableMessage);

            return refund.Id;
        }
        catch (StripeException)
        {
            throw new MarketConflictException(RefundUnavailableMessage);
        }
    }
    private StripeClient CreateClient()
    {
        var secretKey = options.Value.SecretKey;
        if(string.IsNullOrWhiteSpace(secretKey))
            throw new InvalidOperationException("Stripe:SecretKey is not set (user-secrets or environment variable Stripe__SecretKey).");

        return new StripeClient(secretKey);
    }
}
