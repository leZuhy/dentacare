using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Ratings.DentistRatings.Queries.ListMy;

public sealed class ListMyDentistRatingsQueryDto
{
    public required decimal? AverageRating { get; init; }
    public required int RatingCount { get; init; }
    public required PageResult<ListMyDentistRatingsQueryItemDto> Ratings { get; init; }
}

public sealed class ListMyDentistRatingsQueryItemDto
{
    public required int Id { get; init; }
    public required int AppointmentId { get; init; }
    public required DateTime AppointmentStartUtc { get; init; }
    public required int Score { get; init; }
    public required string? Comment { get; init; }
    public required DateTime CreatedAtUtc { get; init; }
    public required DateTime? ModifiedAtUtc { get; init; }
    public required string PatientFirstname { get; init; }
    public required string PatientLastname { get; init; }
}
