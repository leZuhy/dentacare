using Market.Domain.Entities.Appointments;

namespace Market.Application.Modules.Dashboard.Common;

/// <summary>
/// One appointment, only what the chart needs.
/// </summary>
public sealed record AppointmentPoint(DateTime StartUtc, AppointmentStatus Status);