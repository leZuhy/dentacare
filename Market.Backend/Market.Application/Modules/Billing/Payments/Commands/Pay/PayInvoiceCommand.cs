using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Payments.Commands.Pay;

/// <summary>
/// The logged-in patient pays the invoice of one of their own completed appointments.
/// The amount is calculated on the server; the client sends only the currency.
/// Body: { "currencyCode": "EUR" }
/// </summary>
public sealed class PayInvoiceCommand : IRequest<int>
{
    /// <summary>From the route, not from the body.</summary>
    [JsonIgnore]
    public int AppointmentId { get; set; }

    public string CurrencyCode { get; init; } = string.Empty;
}
