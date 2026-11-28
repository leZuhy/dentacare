using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Invoices;
/// <summary>
/// Calculated invoice amounts in BAM, rounded to 2 decimals.
/// </summary>
public sealed record InvoiceAmounts(decimal SubtotalBam, decimal DiscountBam, decimal TotalBam);