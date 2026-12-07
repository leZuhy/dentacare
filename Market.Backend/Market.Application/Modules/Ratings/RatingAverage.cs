using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Ratings;

/// <summary>
/// Average rating without the database: from the sum and count of scores, rounded to 1 decimal.
/// </summary>
public static class RatingAverage
{
    /// <returns>null when there are no ratings.</returns>
    public static decimal? From(int scoreSum, int count)
    {
        if (count == 0)
            return null;

        return Math.Round((decimal)scoreSum / count, 1, MidpointRounding.AwayFromZero);
    }
}
