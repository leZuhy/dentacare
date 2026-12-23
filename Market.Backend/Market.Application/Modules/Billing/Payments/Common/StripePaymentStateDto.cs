namespace Market.Application.Modules.Billing.Payments.Common;

/// <summary>State of the card payment after the server asked Stripe.</summary>
public sealed class StripePaymentStateDto
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public required StripeSessionState State { get; init; }
}
