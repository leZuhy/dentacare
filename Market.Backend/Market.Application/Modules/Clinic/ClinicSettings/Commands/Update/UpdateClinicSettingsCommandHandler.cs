namespace Market.Application.Modules.Clinic.ClinicSettings.Commands.Update;

public sealed class UpdateClinicSettingsCommandHandler(IAppDbContext ctx)
    : IRequestHandler<UpdateClinicSettingsCommand>
{
    public async Task Handle(UpdateClinicSettingsCommand request, CancellationToken ct)
    {
        var settings = await ctx.ClinicSettings.SingleAsync(ct);

        settings.CancellationMinHoursBefore = request.CancellationMinHoursBefore;

        await ctx.SaveChangesAsync(ct);
    }
}
