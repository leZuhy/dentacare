using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Invoices;
/// <summary>
/// Invoice math without the database: subtotal, discount and total.
/// </summary>
public static class InvoiceCalculator
{
    /// <param name="itemPricesBam">PriceAtTimeBam of every appointment service row (one row = one procedure).</param>
    /// <param name="discountPercent">Discount percent of the patient's loyalty tier (0-100).</param>
    public static InvoiceAmounts Calculate(IReadOnlyCollection<decimal> itemPricesBam, decimal discountPercent)
    {
        // Can only happen through a bug: a completed appointment always has the booked service.
        if (itemPricesBam.Count == 0)
            throw new ArgumentException("Invoice mora imati barem jedan item", nameof(itemPricesBam));

        if (discountPercent < 0 || discountPercent > 100)
            throw new ArgumentOutOfRangeException(nameof(discountPercent), "Popust mora biti izmedu 0 i 100");

        var subtotal = Round(itemPricesBam.Sum());

        // The discount can't be bigger than the invoice.
        var discount = Round(Math.Min(subtotal * discountPercent / 100, subtotal));

        var total = subtotal - discount;

        return new InvoiceAmounts(subtotal, discount, total);
    }

    private static decimal Round(decimal amount) =>
        Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}
