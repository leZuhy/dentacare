namespace Market.Application.Modules.Dashboard.Queries.GetPatientDashboard;

/// <summary>
/// Patient dashboard. Times are UTC; the frontend shows them in clinic time.
/// </summary>
public sealed class GetPatientDashboardQueryDto
{
    /// <summary>Scheduled appointments that start in the next 24 hours, nearest first.</summary>
    public required IReadOnlyList<PatientDashboardAppointmentDto> UpcomingAppointments { get; init; }

    /// <summary>The nearest scheduled appointment, or null when there is none.</summary>
    public required PatientDashboardAppointmentDto? NextAppointment { get; init; }

    /// <summary>Null when the patient has no loyalty account.</summary>
    public required PatientDashboardLoyaltyDto? Loyalty { get; init; }

    public required int UnpaidInvoiceCount { get; init; }
}

public sealed class PatientDashboardAppointmentDto
{
    public required int Id { get; init; }
    public required DateTime StartUtc { get; init; }
    public required DateTime EndUtc { get; init; }
    public required string DentistFullName { get; init; }
    public required IReadOnlyList<string> DentalServiceNames { get; init; }
}

public sealed class PatientDashboardLoyaltyDto
{
    public required string TierName { get; init; }

    /// <summary>Points threshold of the current tier, so the frontend can show progress from the start of this tier.</summary>
    public required int CurrentTierMinPoints { get; init; }
    public required int PointsBalance { get; init; }

    /// <summary>Null on the highest tier.</summary>
    public required string? NextTierName { get; init; }

    /// <summary>Points still missing for the next tier; null on the highest tier.</summary>
    public required int? PointsToNextTier { get; init; }
}