namespace Market.Application.Modules.Dashboard.Common;

/// <summary>
/// Number of appointments per status on one local clinic day.
/// </summary>
public sealed class AppointmentsByDayDto
{
    public required DateOnly Date { get; init; }
    public required int Scheduled { get; init; }
    public required int Cancelled { get; init; }
    public required int Completed { get; init; }
}