namespace Market.Application.Modules.Clinic.ClinicSettings.Queries.Get;

public sealed class GetClinicSettingsQueryDto
{
    public required int CancellationMinHoursBefore { get; init; }
}
