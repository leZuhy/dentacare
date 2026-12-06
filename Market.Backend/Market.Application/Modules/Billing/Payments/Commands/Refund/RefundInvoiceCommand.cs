using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Payments.Commands.Refund;

/// <summary>
/// Admin refunds a paid invoice: full amount, same currency and rate as the payment.
/// No body; the invoice id comes from the route.
/// </summary>
public sealed class RefundInvoiceCommand : IRequest
{
    public int InvoiceId { get; init; }
}
