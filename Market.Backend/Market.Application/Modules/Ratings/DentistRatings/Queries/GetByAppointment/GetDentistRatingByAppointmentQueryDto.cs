using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Ratings.DentistRatings.Queries.GetByAppointment;

public sealed class GetDentistRatingByAppointmentQueryDto
{
    public required int Id { get; init; }
    public required int AppointmentId { get; init; }
    public required int Score { get; init; }
    public required string? Comment { get; init; }

    public required DateTime CreatedAtUtc { get; init; }
    public required DateTime? ModifiedAtUtc { get; init; }
}
