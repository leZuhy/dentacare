using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Ratings.DentistRatings.Commands.Upsert;

public sealed class UpsertDentistRatingCommandDto
{
    public required int Id { get; init; }

    /// <summary>true = new rating (201), false = existing rating changed (204).</summary>
    public required bool IsCreated { get; init; }
}
