using Market.Domain.Common;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Domain.Entities.Billing;

/// <summary>
/// One payment or refund of an invoice (Type).
/// Amounts and rate are saved as they were at the moment of payment; a refund copies them from the payment.
/// </summary>
public sealed class PaymentEntity : BaseEntity
{
    public int InvoiceId { get; set; }
    public InvoiceEntity Invoice { get; set; } = null!;
    public PaymentType Type { get; set; }
    public string CurrencyCode { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal AmountBam { get; set; }
    public decimal RateToBam { get; set; }
    public DateTime? RateValidFromUtc { get; set; }
    public PaymentProvider Provider { get; set; }
    public string? ProviderReference { get; set; }
    /// <summary>When the money moved: payment time for a payment, refund time for a refund.</summary>
    public DateTime PaidAtUtc { get; set; }
    public int PointsAwarded { get; set; }

    public static class Constraints
    {
        public const int ProviderReferenceMaxLength = 255;
    }
}
