using Market.Domain.Entities.Billing;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Invoices.Queries.List;

/// <summary>One invoice in the admin list. Payment fields are from the payment row (not the refund).</summary>
public sealed class ListInvoiceQueryDto
{
    public required int Id { get; init; }
    public required int AppointmentId { get; init; }
    public required string PatientFullName { get; init; }
    public required DateTime VisitStartUtc { get; init; }
    public required decimal TotalBam { get; init; }
    public required string PaymentCurrencyCode { get; init; }
    public required decimal PaymentAmount { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public required PaymentProvider Provider { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public required InvoiceStatus Status { get; init; }

}
