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
    public InvoiceStatus Status { get; set; }
    public DateTime IssuedAtUtc { get; set; }
    public ICollection<PaymentEntity> Payments { get; set; } = new List<PaymentEntity>();
}
