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

    /// <summary>One item per procedure (AppointmentService row).</summary>
    public required IReadOnlyList<GetAppointmentInvoiceQueryItemDto> Items { get; init; }
}

/// <summary>One item (procedure) on the invoice.</summary>
public sealed class GetAppointmentInvoiceQueryItemDto
{
    public required string ServiceName { get; init; }
    public required decimal PriceBam { get; init; }
}