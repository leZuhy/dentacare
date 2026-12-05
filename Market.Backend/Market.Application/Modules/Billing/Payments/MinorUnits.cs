using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Payments;

/// <summary>
/// Converts amounts of a two-decimal currency (KM, EUR) to and from its smallest unit (feninzi, cents),
/// as Stripe expects them: 25.56 -> 2556. Pure logic, no database, so it can be unit tested.
/// </summary>
public static class MinorUnits
{
    private const decimal UnitsPerMajor = 100m;

    public static long ToMinorUnits(decimal amount)
    {
        if (amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Amount must be non-negative.");

        var minorUnits = amount * UnitsPerMajor;

        if (minorUnits != decimal.Truncate(minorUnits))
            throw new ArgumentException("Amount has more than 2 decimals", nameof(amount));

        return (long)minorUnits;
    }

    public static decimal FromMinorUnits(long minorUnits)
    {
        if (minorUnits < 0)
            throw new ArgumentOutOfRangeException(nameof(minorUnits), "Amount cannot be negative.");

        return minorUnits / UnitsPerMajor;
    }
}
