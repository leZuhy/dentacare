namespace Market.Application.Modules.Clinic.ClinicSettings.Queries.Get;

public sealed class GetClinicSettingsQueryHandler(IAppDbContext ctx)
    : IRequestHandler<GetClinicSettingsQuery, GetClinicSettingsQueryDto>
{
    public async Task<GetClinicSettingsQueryDto> Handle(GetClinicSettingsQuery request, CancellationToken ct)
    {
        return await ctx.ClinicSettings
            .AsNoTracking()
            .Select(x => new GetClinicSettingsQueryDto
            {
                CancellationMinHoursBefore = x.CancellationMinHoursBefore
            })
            .SingleAsync(ct);
    }
}
