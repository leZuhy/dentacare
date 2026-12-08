namespace Market.Application.Modules.Appointments.Queries.GetMyById;

public sealed class GetMyAppointmentByIdQueryHandler(
    IAppDbContext ctx,
    IAppCurrentUser currentUser)
    : IRequestHandler<GetMyAppointmentByIdQuery, GetMyAppointmentByIdQueryDto>
{
    public async Task<GetMyAppointmentByIdQueryDto> Handle(
        GetMyAppointmentByIdQuery request,
        CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Global filters are off so a deleted dentist doesn't hide the appointment;
        // deleted rows of our own records are excluded by hand.
        // Id AND owner in the same WHERE: somebody else's appointment is simply "not found" (IDOR)
        var dto = await ctx.Appointments
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(x => x.Id == request.Id 
            && !x.IsDeleted
            && x.Patient.UserId == userId
            && !x.Patient.IsDeleted)
            .Select(x => new GetMyAppointmentByIdQueryDto
            {
                Id = x.Id,
                StartUtc = x.StartUtc,
                EndUtc = x.EndUtc,
                Status = x.Status,
                CancelledAtUtc = x.CancelledAtUtc,
                CancelledByRole = x.CancelledByUser == null ? null : x.CancelledByUser.Role,
                DentistFullName = x.Dentist.User.Firstname + " " + x.Dentist.User.Lastname,
                DentistSpecializationName = x.Dentist.Specialization.Name,
                Services = x.Services
                    .Where(s => !s.IsDeleted)
                    .OrderBy(s => s.Id)
                    .Select(s => new GetMyAppointmentByIdQueryServiceDto
                    {
                        Name = s.DentalService.Name,
                        PriceAtTimeBam = s.PriceAtTimeBam
                    })
                    .ToList(),
                TotalPriceBam = x.Services.Where(s => !s.IsDeleted).Sum(s => s.PriceAtTimeBam),
                MedicalRecord = x.MedicalRecord == null || x.MedicalRecord.IsDeleted
                ? null
                : new GetMyAppointmentByIdQueryMedicalRecordDto
                {
                    Findings = x.MedicalRecord.Findings,
                    Therapy = x.MedicalRecord.Therapy,
                    CompletedAtUtc = x.CompletedAtUtc!.Value
                }
            })
            .FirstOrDefaultAsync(ct);

        if (dto is null)
            throw new MarketNotFoundException("Termin nije pronađen.");

        return dto;
    }
}