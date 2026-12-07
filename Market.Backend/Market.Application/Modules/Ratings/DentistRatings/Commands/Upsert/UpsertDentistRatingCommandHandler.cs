using Market.Domain.Entities.Appointments;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Ratings.DentistRatings.Commands.Upsert;

public sealed class UpsertDentistRatingCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser) 
    : IRequestHandler<UpsertDentistRatingCommand,UpsertDentistRatingCommandDto>
{
    public async Task<UpsertDentistRatingCommandDto> Handle(UpsertDentistRatingCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        var appointment = await ctx.Appointments
            .Include(x => x.Rating)
            .Where(x => x.Id == request.AppointmentId && x.Patient.UserId == userId)
            .FirstOrDefaultAsync(ct)
            ?? throw new MarketNotFoundException("Termin nije pronaden.");

        if (appointment.Status != AppointmentStatus.Completed)
            throw new MarketConflictException("Ocijeniti se moze samo zavrsen termin.");

        var rating = appointment.Rating;
        var isCreated = rating is null;

        if(rating is null)
        {
            rating = new DentistRatingEntity();
            appointment.Rating = rating;
        }

        rating.Score = request.Score;

        rating.Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim();

        try
        {
            await ctx.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new MarketConflictException("Termin je vec ocijenjen.");
        }

        return new UpsertDentistRatingCommandDto
        {
            Id = rating.Id,
            IsCreated = isCreated
        };
    }
}
