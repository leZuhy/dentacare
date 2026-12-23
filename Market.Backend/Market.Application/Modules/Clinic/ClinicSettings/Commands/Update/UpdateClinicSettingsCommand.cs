namespace Market.Application.Modules.Clinic.ClinicSettings.Commands.Update;

/// <summary>
/// Changes the business settings of the clinic (admin only).
/// Body: { "cancellationMinHoursBefore": 48 }
/// </summary>
public sealed class UpdateClinicSettingsCommand : IRequest
{
    public int CancellationMinHoursBefore { get; init; }
}
