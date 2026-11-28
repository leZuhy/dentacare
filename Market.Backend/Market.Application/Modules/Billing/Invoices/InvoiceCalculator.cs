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
    /// <param name="discountBam">Discount in BAM. 0 until loyalty discount is added (#21).</param>
    
    public static InvoiceAmounts Calculate(IReadOnlyCollection<decimal> itemPricesBam, decimal discountBam)
    {
        // Can only happen through a bug: a completed appointment always has the booked service.
        if (itemPricesBam.Count == 0)
            throw new ArgumentException("Invoice mora imati barem jedan item", nameof(itemPricesBam));

        if (discountBam < 0)
            throw new ArgumentOutOfRangeException(nameof(discountBam), "Popust ne smije biti negativan");

        var subtotal = Round(itemPricesBam.Sum());

        // The discount can't be bigger than the invoice.
        var discount = Round(Math.Min(discountBam, subtotal));

        var total = subtotal - discount;

        return new InvoiceAmounts(subtotal, discount, total);
    }

    private static decimal Round(decimal amount) =>
        Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}
