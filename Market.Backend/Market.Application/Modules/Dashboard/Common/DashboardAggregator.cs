using Market.Application.Modules.Appointments.Common;
using Market.Domain.Entities.Appointments;
using Market.Domain.Entities.Billing;

namespace Market.Application.Modules.Dashboard.Common;

/// <summary>
/// Groups dashboard data by local clinic day or month. Pure logic, no database, so it can be unit tested.
/// </summary>
public static class DashboardAggregator
{
    /// <summary>
    /// One row for every local day from fromDate to toDate (both included), 0 when a day has no appointments.
    /// </summary>
    public static List<AppointmentsByDayDto> AppointmentsByDay(
        IReadOnlyCollection<AppointmentPoint> appointments,
        DateOnly fromDate,
        DateOnly toDate,
        TimeZoneInfo timeZone)
    {
        if (toDate < fromDate)
            throw new ArgumentException("toDate must not be before fromDate", nameof(toDate));


        var byDay = appointments.ToLookup(x => ClinicDay.Today(x.StartUtc, timeZone));

        var result = new List<AppointmentsByDayDto>();

        for(var date = fromDate; date <= toDate; date = date.AddDays(1))
        {
            var dayAppointments = byDay[date];

            result.Add(new AppointmentsByDayDto
            {
                Date = date,
                Scheduled = dayAppointments.Count(x => x.Status == AppointmentStatus.Scheduled),
                Cancelled = dayAppointments.Count(x => x.Status == AppointmentStatus.Cancelled),
                Completed = dayAppointments.Count(x => x.Status == AppointmentStatus.Completed)
            });
        }

        return result;
    }

    /// <summary>
    /// One row for every local month, starting with the month of firstMonth, monthCount months in total.
    /// Payments add, refunds subtract, each in the month of its own PaidAtUtc. 0 when a month has nothing.
    /// </summary>
    public static List<RevenueByMonthDto> NetRevenueByMonth(
        IReadOnlyCollection<PaymentPoint> payments,
        DateOnly firstMonth,
        int monthCount,
        TimeZoneInfo timeZone)
    {
        if (monthCount < 1)
            throw new ArgumentOutOfRangeException(nameof(monthCount), "monthCount must be at least 1");

        var byMonth = payments.ToLookup(x =>
        {
            var localDate = ClinicDay.Today(x.PaidAtUtc, timeZone);
            return new DateOnly(localDate.Year, localDate.Month, 1);
        });

        var result = new List<RevenueByMonthDto>();
        var month = new DateOnly(firstMonth.Year, firstMonth.Month, 1);

        for(var i = 0; i < monthCount; i++)
        {
            var monthPayments = byMonth[month];

            var paid = monthPayments.Where(x => x.Type == PaymentType.Payment).Sum(x => x.AmountBam);
            var refunded = monthPayments.Where(x => x.Type == PaymentType.Refund).Sum(x => x.AmountBam);

            result.Add(new RevenueByMonthDto
            {
                Year = month.Year,
                Month = month.Month,
                NetBam = paid - refunded
            });

            month = month.AddMonths(1);
        }

        return result;
    }
}