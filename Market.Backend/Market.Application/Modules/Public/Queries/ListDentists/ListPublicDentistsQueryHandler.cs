using Market.Application.Modules.Ratings;

namespace Market.Application.Modules.Public.Queries.ListDentists;

public sealed class ListPublicDentistsQueryHandler(IAppDbContext ctx)
    : IRequestHandler<ListPublicDentistsQuery, PageResult<ListPublicDentistsQueryDto>>
{
    public async Task<PageResult<ListPublicDentistsQueryDto>> Handle(ListPublicDentistsQuery request, CancellationToken ct)
    {
        // only dentists whose account is enabled; deleted ones are hidden by the global filter
        var q = ctx.Dentists
            .AsNoTracking()
            .Where(x => x.User.IsEnabled);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim().ToLower();
            q = q.Where(x => (x.User.Firstname + " " + x.User.Lastname).ToLower().Contains(search));
        }

        if (request.SpecializationId is not null)
            q = q.Where(x => x.SpecializationId == request.SpecializationId);

        // Sum and count of ratings come from the database; the average is computed in C# (RatingAverage)
        var rowQuery = q
            .OrderBy(x => x.User.Lastname)
            .ThenBy(x => x.User.Firstname)
            .ThenBy(x => x.Id)
            .Select(x => new DentistRow
            {
                Id = x.Id,
                Firstname = x.User.Firstname,
                Lastname = x.User.Lastname,
                SpecializationId = x.SpecializationId,
                SpecializationName = x.Specialization.Name,
                Bio = x.Bio,
                RatingSum = ctx.DentistRatings
                    .Where(r => r.Appointment.DentistId == x.Id)
                    .Sum(r => r.Score),
                RatingCount = ctx.DentistRatings
                    .Count(r => r.Appointment.DentistId == x.Id)
            });

        var page = await PageResult<DentistRow>.FromQueryableAsync(rowQuery, request.Paging, ct);

        return page.Map(x => new ListPublicDentistsQueryDto
        {
            Id = x.Id,
            Firstname = x.Firstname,
            Lastname = x.Lastname,
            SpecializationId = x.SpecializationId,
            SpecializationName = x.SpecializationName,
            Bio = x.Bio,
            AverageRating = RatingAverage.From(x.RatingSum, x.RatingCount),
            RatingCount = x.RatingCount
        });
    }

    /// <summary>One dentist as read from the database, before the average is computed.</summary>
    private sealed class DentistRow
    {
        public required int Id { get; init; }
        public required string Firstname { get; init; }
        public required string Lastname { get; init; }
        public required int SpecializationId { get; init; }
        public required string SpecializationName { get; init; }
        public required string? Bio { get; init; }
        public required int RatingSum { get; init; }
        public required int RatingCount { get; init; }
    }
}