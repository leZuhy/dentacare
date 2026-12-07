using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Ratings.DentistRatings.Queries.GetByAppointment;

public sealed class GetDentistRatingByAppointmentQueryHandler(IAppCurrentUser currentUser, IAppDbContext ctx)
    : IRequestHandler<GetDentistRatingByAppointmentQuery, GetDentistRatingByAppointmentQueryDto>
{
    public async Task<GetDentistRatingByAppointmentQueryDto> Handle(GetDentistRatingByAppointmentQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        var isAdmin = currentUser.IsAdmin;

        // Somebody else's appointment, a missing one and an appointment without a rating give the same 404.
        return await ctx.DentistRatings
            .AsNoTracking()
            .Where(x => x.AppointmentId == request.AppointmentId)
            .Where(x => isAdmin
                || x.Appointment.Patient.UserId == userId
                || x.Appointment.Dentist.UserId == userId)
            .Select(x => new GetDentistRatingByAppointmentQueryDto
            {
                Id = x.Id,
                AppointmentId = x.AppointmentId,
                Score = x.Score,
                Comment = x.Comment,
                CreatedAtUtc = x.CreatedAtUtc,
                ModifiedAtUtc = x.ModifiedAtUtc
            })
            .FirstOrDefaultAsync(ct)
            ?? throw new MarketNotFoundException("Ocjena nije pronadena.");
    }
}
