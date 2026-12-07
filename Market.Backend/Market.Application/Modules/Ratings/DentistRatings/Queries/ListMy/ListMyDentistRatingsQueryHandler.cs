using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Ratings.DentistRatings.Queries.ListMy;

public sealed class ListMyDentistRatingsQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<ListMyDentistRatingsQuery,ListMyDentistRatingsQueryDto>
{
    public async Task<ListMyDentistRatingsQueryDto> Handle(ListMyDentistRatingsQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        var myRatings = ctx.DentistRatings
            .AsNoTracking()
            .Where(x => x.Appointment.Dentist.UserId == userId);

        var count = await myRatings.CountAsync(ct);
        var sum = count == 0 ? 0 : await myRatings.SumAsync(x => x.Score, ct);

        var projectedQuery = myRatings
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .Select(x => new ListMyDentistRatingsQueryItemDto
            {
                Id = x.Id,
                AppointmentId = x.AppointmentId,
                AppointmentStartUtc = x.Appointment.StartUtc,
                Score = x.Score,
                Comment = x.Comment,
                CreatedAtUtc = x.CreatedAtUtc,
                ModifiedAtUtc = x.ModifiedAtUtc,
                PatientFirstname = x.Appointment.Patient.User.Firstname,
                PatientLastname = x.Appointment.Patient.User.Lastname
            });

        var page = await PageResult<ListMyDentistRatingsQueryItemDto>.FromQueryableAsync(projectedQuery, request.Paging, ct);

        return new ListMyDentistRatingsQueryDto
        {
            AverageRating = RatingAverage.From(sum, count),
            RatingCount = count,
            Ratings = page
        };

    }
}
