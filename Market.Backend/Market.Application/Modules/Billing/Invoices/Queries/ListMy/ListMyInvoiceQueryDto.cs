using Market.Domain.Entities.Billing;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Invoices.Queries.ListMy;

/// <summary>One invoice in the patient's list. Amounts in BAM and in the invoice currency.</summary>
public sealed class ListMyInvoiceQueryDto
{
    public required int InvoiceId { get; init; }
    public required int AppointmentId { get; init; }
    public required DateTime VisitStartUtc { get; init; }
    public required string DentistFullName { get; init; }
    public required decimal TotalBam { get; init; }
    public required string CurrencyCode { get; init; }
    public required decimal AmountInCurrency { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public required InvoiceStatus Status { get; init; }
}
