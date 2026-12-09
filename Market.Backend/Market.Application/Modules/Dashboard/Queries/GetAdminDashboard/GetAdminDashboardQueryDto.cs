using Market.Application.Modules.Dashboard.Common;

namespace Market.Application.Modules.Dashboard.Queries.GetAdminDashboard;

/// <summary>
/// Admin dashboard. Months and days are local clinic time; amounts are in KM.
/// </summary>
public sealed class GetAdminDashboardQueryDto
{
    public required int PatientCount { get; init; }

    /// <summary>Appointments that start in this local month, per status.</summary>
    public required AdminDashboardStatusCountsDto AppointmentsThisMonth { get; init; }

    /// <summary>Payments minus refunds in this local month.</summary>
    public required decimal NetRevenueThisMonthBam { get; init; }

    public required int UnpaidInvoiceCount { get; init; }

    /// <summary>Last 30 local days (today included), oldest first.</summary>
    public required IReadOnlyList<AppointmentsByDayDto> AppointmentsByDay { get; init; }

    /// <summary>Last 6 local months (this month included), oldest first.</summary>
    public required IReadOnlyList<RevenueByMonthDto> RevenueByMonth { get; init; }
}

public sealed class AdminDashboardStatusCountsDto
{
    public required int Scheduled { get; init; }
    public required int Cancelled { get; init; }
    public required int Completed { get; init; }
}