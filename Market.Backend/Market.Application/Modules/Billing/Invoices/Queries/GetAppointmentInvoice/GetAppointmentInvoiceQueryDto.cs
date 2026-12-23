using Market.Domain.Entities.Billing;

namespace Market.Application.Modules.Billing.Invoices.Queries.GetAppointmentInvoice;

/// <summary>Invoice of one completed appointment. Times are UTC.</summary>
public sealed class GetAppointmentInvoiceQueryDto
{
    public required int Id { get; init; }
    public required int AppointmentId { get; init; }
    public required DateTime IssuedAtUtc { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public required InvoiceStatus Status { get; init; }

    public required decimal SubtotalBam { get; init; }
    public required decimal DiscountBam { get; init; }

    /// <summary>Discount percent of the patient's tier when the visit was completed.</summary>
    public required decimal DiscountPercent { get; init; }

    /// <summary>Tier name when the visit was completed. Null for invoices before #21.</summary>
    public required string? LoyaltyTierName { get; init; }
    public required decimal TotalBam { get; init; }

    /// <summary>Currency of the invoice; the patient pays in it. BAM until the patient changes it.</summary>
    public required string CurrencyCode { get; init; }

    /// <summary>TotalBam in CurrencyCode, locked when the currency was chosen.</summary>
    public required decimal AmountInCurrency { get; init; }

    /// <summary>How many KM one unit of CurrencyCode is worth (EUR 1.95583, BAM 1).</summary>
    public required decimal RateToBam { get; init; }

    /// <summary>From when the used rate is valid. Null for BAM.</summary>
    public required DateTime? RateValidFromUtc { get; init; }

    /// <summary>
    /// True when the invoice is unpaid and a card payment was started.
    /// Its state is known only to Stripe (POST .../invoice/stripe-confirm).
    /// </summary>
    public required bool HasStripeSession { get; init; }

    /// <summary>One item per procedure (AppointmentService row).</summary>
    public required IReadOnlyList<GetAppointmentInvoiceQueryItemDto> Items { get; init; }

    /// <summary>Payment of the invoice. Null while the invoice is unpaid.</summary>
    public required GetAppointmentInvoiceQueryPaymentDto? Payment { get; init; }

    /// <summary>Refund of the invoice. Null unless the invoice was refunded.</summary>
    public required GetAppointmentInvoiceQueryRefundDto? Refund { get; init; }
}

/// <summary>One item (procedure) on the invoice.</summary>
public sealed class GetAppointmentInvoiceQueryItemDto
{
    public required string ServiceName { get; init; }
    public required decimal PriceBam { get; init; }
}

/// <summary>Payment of the invoice, as it was at the moment of payment. Times are UTC.</summary>

public sealed class GetAppointmentInvoiceQueryPaymentDto
{
    public required string CurrencyCode { get; init; }
    public required decimal Amount { get; init; }
    public required decimal AmountBam { get; init; }
    public required decimal RateToBam { get; init; }

    /// <summary>From when the used rate was valid. Null for BAM.</summary>
    public required DateTime? RateValidFromUtc { get; init; }
    public required DateTime PaidAtUtc { get; init; }

    /// <summary>Loyalty points the patient got for this payment.</summary>
    public required int PointsAwarded { get; init; }
}

/// <summary>Refund of the invoice: same currency and amount as the payment. Times are UTC.</summary>
public sealed class GetAppointmentInvoiceQueryRefundDto
{
    public required string CurrencyCode { get; init; }
    public required decimal Amount { get; init; }
    public required DateTime RefundedAtUtc { get; init; }

    /// <summary>Loyalty points taken back from the patient (positive number).</summary>
    public required int PointsReversed { get; init; }
}