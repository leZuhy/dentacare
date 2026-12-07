using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Public.Queries.ListDentistRatings;

public sealed class ListPublicDentistRatingsQueryDto
{
    public required int Id { get; init; }
    public required int Score { get; init; }
    public required string? Comment { get; init; }
    public required DateTime CreatedAtUtc { get; init; }
    public required string PatientDisplayName { get; init; }
}
