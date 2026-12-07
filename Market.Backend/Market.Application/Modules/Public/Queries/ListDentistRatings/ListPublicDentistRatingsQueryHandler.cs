using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Public.Queries.ListDentistRatings;

public sealed class ListPublicDentistRatingsQueryHandler(IAppDbContext ctx)
    : IRequestHandler<ListPublicDentistRatingsQuery,PageResult<ListPublicDentistRatingsQueryDto>>
{
    public async Task<PageResult<ListPublicDentistRatingsQueryDto>> Handle(ListPublicDentistRatingsQuery request, CancellationToken ct)
    {
        var dentistExists = await ctx.Dentists
            .AnyAsync(x => x.Id == request.DentistId && x.User.IsEnabled,ct);

        if (!dentistExists)
            throw new MarketNotFoundException("Stomatolog nije pronaden.");

        var projectedQuery = ctx.DentistRatings
            .AsNoTracking()
            .Where(x => x.Appointment.DentistId == request.DentistId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .Select(x => new ListPublicDentistRatingsQueryDto
            {
                Id = x.Id,
                Score = x.Score,
                Comment = x.Comment,
                CreatedAtUtc = x.CreatedAtUtc,
                PatientDisplayName = x.Appointment.Patient.User.Firstname + " "
                    + x.Appointment.Patient.User.Lastname.Substring(0, 1) + "."
            });

        return await PageResult<ListPublicDentistRatingsQueryDto>.FromQueryableAsync(projectedQuery, request.Paging, ct);
    }
}
