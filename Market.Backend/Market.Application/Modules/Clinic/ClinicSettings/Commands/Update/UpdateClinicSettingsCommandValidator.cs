using Market.Domain.Entities.Clinic;

namespace Market.Application.Modules.Clinic.ClinicSettings.Commands.Update;

public sealed class UpdateClinicSettingsCommandValidator : AbstractValidator<UpdateClinicSettingsCommand>
{
    public UpdateClinicSettingsCommandValidator()
    {
        RuleFor(x => x.CancellationMinHoursBefore)
            .InclusiveBetween(ClinicSettingsEntity.Constraints.CancellationHoursMin, ClinicSettingsEntity.Constraints.CancellationHoursMax)
            .WithMessage($"Rok mora biti između {ClinicSettingsEntity.Constraints.CancellationHoursMin} i {ClinicSettingsEntity.Constraints.CancellationHoursMax} sati");
    }
}
