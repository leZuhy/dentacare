using Market.Application.Modules.Dashboard.Common;
using Market.Domain.Entities.Appointments;
using Market.Domain.Entities.Billing;

namespace Market.Tests.DashboardTests.UnitTests;

public sealed class DashboardAggregatorUnitTests
{
    private static readonly TimeZoneInfo Sarajevo = TimeZoneInfo.FindSystemTimeZoneById("Europe/Sarajevo");

    private static DateTime Utc(int year, int month, int day, int hour, int minute = 0) =>
        new(year, month, day, hour, minute, 0, DateTimeKind.Utc);

    [Fact]
    public void AppointmentsByDay_DaysWithoutAppointments_AreZero()
    {
        var result = DashboardAggregator.AppointmentsByDay(
            [], new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 12), Sarajevo);

        Assert.Equal(3, result.Count);
        Assert.Equal(new DateOnly(2027, 1, 10), result[0].Date);
        Assert.Equal(new DateOnly(2027, 1, 12), result[2].Date);
        Assert.All(result, x =>
        {
            Assert.Equal(0, x.Scheduled);
            Assert.Equal(0, x.Cancelled);
            Assert.Equal(0, x.Completed);
        });
    }

    [Fact]
    public void AppointmentsByDay_CountsEachStatusSeparately()
    {
        AppointmentPoint[] appointments =
        [
            new(Utc(2027, 1, 10, 9), AppointmentStatus.Completed),
            new(Utc(2027, 1, 10, 10), AppointmentStatus.Completed),
            new(Utc(2027, 1, 10, 11), AppointmentStatus.Cancelled),
            new(Utc(2027, 1, 10, 12), AppointmentStatus.Scheduled)
        ];

        var day = Assert.Single(DashboardAggregator.AppointmentsByDay(
            appointments, new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 10), Sarajevo));

        Assert.Equal(1, day.Scheduled);
        Assert.Equal(1, day.Cancelled);
        Assert.Equal(2, day.Completed);
    }

    [Fact]
    public void AppointmentsByDay_HalfPastMidnightLocal_CountsOnNextDay()
    {
        // 10.01.2027 23:30 UTC = 11.01. 00:30 local (UTC+1)
        AppointmentPoint[] appointments = [new(Utc(2027, 1, 10, 23, 30), AppointmentStatus.Scheduled)];

        var result = DashboardAggregator.AppointmentsByDay(
            appointments, new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 11), Sarajevo);

        Assert.Equal(0, result[0].Scheduled);
        Assert.Equal(1, result[1].Scheduled);
    }

    [Fact]
    public void AppointmentsByDay_SpringClockChangeDay_IsOneDayWithAllItsAppointments()
    {
        // 28.03.2027 has 23 h: 00:30 local (UTC+1) = 27.03. 23:30 UTC, 23:30 local (UTC+2) = 21:30 UTC
        AppointmentPoint[] appointments =
        [
            new(Utc(2027, 3, 27, 23, 30), AppointmentStatus.Completed),
            new(Utc(2027, 3, 28, 21, 30), AppointmentStatus.Completed)
        ];

        var result = DashboardAggregator.AppointmentsByDay(
            appointments, new DateOnly(2027, 3, 27), new DateOnly(2027, 3, 29), Sarajevo);

        Assert.Equal(3, result.Count);
        Assert.Equal(0, result[0].Completed);
        Assert.Equal(2, result[1].Completed);
        Assert.Equal(0, result[2].Completed);
    }

    [Fact]
    public void AppointmentsByDay_AppointmentsOutsideRange_AreIgnored()
    {
        AppointmentPoint[] appointments = [new(Utc(2027, 1, 20, 9), AppointmentStatus.Scheduled)];

        var day = Assert.Single(DashboardAggregator.AppointmentsByDay(
            appointments, new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 10), Sarajevo));

        Assert.Equal(0, day.Scheduled);
    }

    [Fact]
    public void AppointmentsByDay_ToDateBeforeFromDate_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => DashboardAggregator.AppointmentsByDay(
            [], new DateOnly(2027, 1, 12), new DateOnly(2027, 1, 10), Sarajevo));
    }

    [Fact]
    public void NetRevenueByMonth_MonthsWithoutPayments_AreZero()
    {
        var result = DashboardAggregator.NetRevenueByMonth([], new DateOnly(2026, 11, 15), 3, Sarajevo);

        Assert.Equal(3, result.Count);
        Assert.Equal((2026, 11), (result[0].Year, result[0].Month));
        Assert.Equal((2027, 1), (result[2].Year, result[2].Month));
        Assert.All(result, x => Assert.Equal(0m, x.NetBam));
    }

    [Fact]
    public void NetRevenueByMonth_RefundInSameMonth_IsSubtracted()
    {
        PaymentPoint[] payments =
        [
            new(Utc(2027, 1, 5, 10), PaymentType.Payment, 100m),
            new(Utc(2027, 1, 6, 10), PaymentType.Payment, 50.50m),
            new(Utc(2027, 1, 20, 10), PaymentType.Refund, 100m)
        ];

        var month = Assert.Single(DashboardAggregator.NetRevenueByMonth(payments, new DateOnly(2027, 1, 1), 1, Sarajevo));

        Assert.Equal(50.50m, month.NetBam);
    }

    [Fact]
    public void NetRevenueByMonth_RefundInLaterMonth_IsSubtractedInRefundMonth()
    {
        PaymentPoint[] payments =
        [
            new(Utc(2027, 1, 5, 10), PaymentType.Payment, 100m),
            new(Utc(2027, 2, 3, 10), PaymentType.Refund, 100m)
        ];

        var result = DashboardAggregator.NetRevenueByMonth(payments, new DateOnly(2027, 1, 1), 2, Sarajevo);

        Assert.Equal(100m, result[0].NetBam);
        Assert.Equal(-100m, result[1].NetBam);
    }

    [Fact]
    public void NetRevenueByMonth_HalfPastMidnightOnFirstDayLocal_CountsInNewMonth()
    {
        // 31.01.2027 23:30 UTC = 01.02. 00:30 local (UTC+1)
        PaymentPoint[] payments = [new(Utc(2027, 1, 31, 23, 30), PaymentType.Payment, 80m)];

        var result = DashboardAggregator.NetRevenueByMonth(payments, new DateOnly(2027, 1, 1), 2, Sarajevo);

        Assert.Equal(0m, result[0].NetBam);
        Assert.Equal(80m, result[1].NetBam);
    }

    [Fact]
    public void NetRevenueByMonth_PaymentsOutsideRange_AreIgnored()
    {
        PaymentPoint[] payments = [new(Utc(2026, 12, 10, 10), PaymentType.Payment, 80m)];

        var month = Assert.Single(DashboardAggregator.NetRevenueByMonth(payments, new DateOnly(2027, 1, 1), 1, Sarajevo));

        Assert.Equal(0m, month.NetBam);
    }

    [Fact]
    public void NetRevenueByMonth_ZeroMonths_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DashboardAggregator.NetRevenueByMonth([], new DateOnly(2027, 1, 1), 0, Sarajevo));
    }
}