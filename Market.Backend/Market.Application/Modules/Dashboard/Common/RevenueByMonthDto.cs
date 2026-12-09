namespace Market.Application.Modules.Dashboard.Common;

/// <summary>
/// Net revenue (payments minus refunds) in KM for one local clinic month.
/// </summary>
public sealed class RevenueByMonthDto
{
    public required int Year { get; init; }
    public required int Month { get; init; }
    public required decimal NetBam { get; init; }
}