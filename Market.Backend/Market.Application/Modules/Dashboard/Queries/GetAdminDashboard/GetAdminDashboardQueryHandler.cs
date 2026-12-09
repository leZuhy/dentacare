using Market.Application.Modules.Appointments.Common;
using Market.Application.Modules.Dashboard.Common;
using Market.Shared.Options;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Dashboard.Queries.GetAdminDashboard;

/// <summary>
/// Admin dashboard: patients, this month's appointments per status, net revenue and unpaid invoices,
/// plus appointments per day (last 30 days) and net revenue per month (last 6 months), in local clinic time.
/// </summary>
public sealed class GetAdminDashboardQueryHandler(IAppDbContext ctx, TimeProvider timeProvider,
    IOptions<ClinicOptions> clinicOptions) : IRequestHandler<GetAdminDashboardQuery, GetAdminDashboardQueryDto>
{
    private const int ChartDays = 30;
    private const int ChartMonths = 6;

    public async Task<GetAdminDashboardQueryDto> Handle(GetAdminDashboardQuery request, CancellationToken ct)
    {
        // 1. today and this month in local clinic time
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(clinicOptions.Value.TimeZoneId);
        var today = ClinicDay.Today(timeProvider.GetUtcNow().UtcDateTime, timeZone);
        var (monthFromUtc, monthToUtc) = ClinicDay.MonthToUtcRange(today.Year, today.Month, timeZone);

        var patientCount = await ctx.Patients.CountAsync(ct);

        var unpaidInvoiceCount = await ctx.Invoices
            .CountAsync(x => x.Status == Domain.Entities.Billing.InvoiceStatus.Unpaid, ct);

        var monthCounts = await ctx.Appointments
            .Where(x => x.StartUtc >= monthFromUtc && x.StartUtc < monthToUtc)
            .GroupBy(x => x.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, ct);

        // 3. chart 1: only start and status of appointments in the last 30 local days
        var firstDay = today.AddDays(-(ChartDays - 1));
        var daysFromUtc = ClinicDay.ToUtcRange(firstDay, timeZone).FromUtc;
        var daysToUtc = ClinicDay.ToUtcRange(today, timeZone).ToUtc;


        var appointments = await ctx.Appointments
            .AsNoTracking()
            .Where(x => x.StartUtc >= daysFromUtc && x.StartUtc < daysToUtc)
            .Select(x => new AppointmentPoint(x.StartUtc, x.Status))
            .ToListAsync(ct);


        var appointmentsByDay = DashboardAggregator.AppointmentsByDay(appointments, firstDay, today, timeZone);

        // 4. chart 2: payments and refunds in the last 6 local months
        var firstMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(-(ChartMonths - 1));
        var monthsFromUtc = ClinicDay.MonthToUtcRange(firstMonth.Year, firstMonth.Month, timeZone).FromUtc;

        var payments = await ctx.Payments
            .AsNoTracking()
            .Where(x => x.PaidAtUtc >= monthsFromUtc && x.PaidAtUtc < monthToUtc)
            .Select(x => new PaymentPoint(x.PaidAtUtc, x.Type, x.AmountBam))
            .ToListAsync(ct);

        var revenueByMonth = DashboardAggregator.NetRevenueByMonth(payments, firstMonth, ChartMonths, timeZone);

        return new GetAdminDashboardQueryDto
        {
            PatientCount = patientCount,
            AppointmentsThisMonth = new AdminDashboardStatusCountsDto
            {
                Scheduled = monthCounts.GetValueOrDefault(Domain.Entities.Appointments.AppointmentStatus.Scheduled),
                Cancelled = monthCounts.GetValueOrDefault(Domain.Entities.Appointments.AppointmentStatus.Cancelled),
                Completed = monthCounts.GetValueOrDefault(Domain.Entities.Appointments.AppointmentStatus.Completed)
            },
            // this month is the last month of the chart, so the same calculation is not written twice
            NetRevenueThisMonthBam = revenueByMonth[^1].NetBam,
            UnpaidInvoiceCount = unpaidInvoiceCount,
            AppointmentsByDay = appointmentsByDay,
            RevenueByMonth = revenueByMonth
        };
    }
}
