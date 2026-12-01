using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Invoices.Commands.ChangeCurrency;

/// <summary>
/// The logged-in patient changes the currency of an unpaid invoice of their own appointment.
/// The server converts the total and locks the amount and rate on the invoice.
/// Body: { "currencyCode": "EUR" }
/// </summary>
public sealed class ChangeInvoiceCurrencyCommand : IRequest
{
    [JsonIgnore]
    public int AppointmentId { get; set; }
    public string CurrencyCode { get; init; } = string.Empty;
}
