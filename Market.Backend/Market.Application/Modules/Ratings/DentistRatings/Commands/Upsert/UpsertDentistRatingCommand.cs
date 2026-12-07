using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Ratings.DentistRatings.Commands.Upsert;

/// <summary>
/// The logged-in patient rates the dentist for own completed appointment.
/// Creates the rating if it doesn't exist, otherwise changes the same row.
/// Body: { "score": 5, "comment": "..." }
/// </summary>
public sealed class UpsertDentistRatingCommand : IRequest<UpsertDentistRatingCommandDto>
{
    [JsonIgnore]
    public int AppointmentId { get; set; }
    public int Score { get; init; }
    public string? Comment { get; init; }
}
