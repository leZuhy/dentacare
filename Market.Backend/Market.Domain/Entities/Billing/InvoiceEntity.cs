using Market.Domain.Common;
using Market.Domain.Entities.Appointments;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Domain.Entities.Billing;
/// <summary>
/// Invoice for one completed appointment (1:1 with Appointment).
/// Created together with completing the appointment.
/// Items are the appointment's AppointmentService rows.
/// </summary>
public sealed class InvoiceEntity : BaseEntity
{
    /// <summary>Currency in which all *Bam amounts are kept.</summary>
    public const string BaseCurrencyCode = "BAM";

    public int AppointmentId { get; set; }
    public AppointmentEntity Appointment { get; set; } = null!;

    /// <summary>Sum of PriceAtTimeBam of all appointment services.</summary>
    public decimal SubtotalBam { get; set; }

    /// <summary>Loyalty discount in BAM: SubtotalBam * DiscountPercent / 100, rounded.</summary>
    public decimal DiscountBam { get; set; }

    /// <summary>Discount percent of the patient's tier when the visit was completed.</summary>
    public decimal DiscountPercent { get; set; }

    /// <summary>Name of the patient's tier when the visit was completed. Null for invoices before #21.</summary>
    public string? LoyaltyTierName { get; set; }

    /// <summary>SubtotalBam - DiscountBam, never below 0.</summary>
    public decimal TotalBam { get; set; }


    /// <summary>Currency the patient will pay in. New invoice: BAM.</summary>
    public string CurrencyCode { get; set; } = BaseCurrencyCode;

    /// <summary>TotalBam converted to CurrencyCode.</summary>
    public decimal AmountInCurrency { get; set; }

    /// <summary>How many KM one unit of CurrencyCode is worth (EUR 1.95583, BAM 1).</summary>
    public decimal RateToBam { get; set; }

    /// <summary>From when the used rate is valid. Null for BAM.</summary>
    public DateTime? RateValidFromUtc { get; set; }

    /// <summary>When the patient last changed the currency. Null if never changed.</summary>
    public DateTime? CurrencyChangedAtUtc { get; set; }
    public InvoiceStatus Status { get; set; }
    public DateTime IssuedAtUtc { get; set; }
    public ICollection<PaymentEntity> Payments { get; set; } = new List<PaymentEntity>();
}
