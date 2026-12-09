using Market.Application.Modules.Appointments.Common;
using Market.Application.Modules.Dashboard.Queries.GetAdminDashboard;
using Market.Application.Modules.Dashboard.Queries.GetPatientDashboard;
using Market.Domain.Entities.Appointments;
using Market.Domain.Entities.Billing;
using Market.Domain.Entities.Catalog;
using Market.Shared.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.DashboardTests.IntegrationTests;

/// <summary>
/// #30: GET api/dashboard/patient and GET api/dashboard/admin.
/// The database is shared by all tests, so admin numbers are checked as the difference
/// before and after adding data, never as absolute values.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class DashboardIntegrationTests
{
    private const string DentistPassword = "Dentist123!";
    private const string PatientPassword = "Lozinka123";
    private const string PatientDashboardUrl = "api/dashboard/patient";
    private const string AdminDashboardUrl = "api/dashboard/admin";

    private readonly CustomWebApplicationFactory<Program> _factory;

    public DashboardIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private sealed record CreatedResponse(int Id);

    // ===== helpers =====

    private async Task<string> RegisterPatientAsync()
    {
        var client = _factory.CreateClient();
        var email = $"dashboard-{Guid.NewGuid():N}@test.local";

        var response = await client.PostAsJsonAsync("api/auth/register", new
        {
            Firstname = "Test",
            Lastname = "Pacijent",
            Email = email,
            Password = PatientPassword,
            Address = "Titova 10",
            City = "Sarajevo"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return email;
    }

    private Task<HttpClient> LoginPatientAsync(string email) =>
        _factory.GetAuthenticatedClientAsync(email, PatientPassword);

    /// <summary>New dentist through the admin API. Returns his id and a client logged in as him.</summary>
    private async Task<(int Id, HttpClient Client)> CreateDentistAsync()
    {
        var admin = await _factory.GetAuthenticatedClientAsync();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
        var specializationId = await db.Specializations.Select(x => x.Id).FirstAsync();

        var email = $"dashboard-dentist-{Guid.NewGuid():N}@test.local";
        var response = await admin.PostAsJsonAsync("api/dentists", new
        {
            Firstname = "Dashboard",
            Lastname = "Test",
            Email = email,
            Password = DentistPassword,
            SpecializationId = specializationId
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var id = (await response.Content.ReadFromJsonAsync<CreatedResponse>())!.Id;
        var client = await _factory.GetAuthenticatedClientAsync(email, DentistPassword);
        return (id, client);
    }

    /// <summary>An appointment written directly into the database, with one service at 50 KM.</summary>
    private async Task<int> AddAppointmentAsync(
        string patientEmail, int dentistId, DateTime startUtc, AppointmentStatus status = AppointmentStatus.Scheduled)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();

        var categoryId = await db.ServiceCategories.Select(x => x.Id).FirstAsync();
        var service = new DentalServiceEntity
        {
            CategoryId = categoryId,
            Name = $"Usluga {Guid.NewGuid():N}",
            PriceBam = 50m,
            DurationMinutes = 30,
            IsActive = true
        };

        var patientId = await db.Patients
            .Where(p => p.User.Email == patientEmail)
            .Select(p => p.Id)
            .SingleAsync();

        var appointment = new AppointmentEntity
        {
            PatientId = patientId,
            DentistId = dentistId,
            StartUtc = startUtc,
            EndUtc = startUtc.AddMinutes(30),
            Status = status,
            CancelledAtUtc = status == AppointmentStatus.Cancelled ? DateTime.UtcNow : null,
            Services = new List<AppointmentServiceEntity>
            {
                new() { DentalService = service, PriceAtTimeBam = 50m }
            }
        };
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync();

        return appointment.Id;
    }

    /// <summary>
    /// An appointment completed through the API (creates a 50 KM invoice).
    /// Starts an hour ago, or at the given time (must not be in the future).
    /// </summary>
    private async Task<int> AddCompletedAppointmentAsync(
        string patientEmail, int dentistId, HttpClient dentist, DateTime? startUtc = null)
    {
        var id = await AddAppointmentAsync(patientEmail, dentistId, startUtc ?? DateTime.UtcNow.AddHours(-1));

        var response = await dentist.PostAsJsonAsync($"api/appointments/{id}/complete", new
        {
            Findings = "Kontrola",
            Therapy = (string?)null,
            AdditionalDentalServiceIds = Array.Empty<int>()
        });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        return id;
    }

    private static async Task PayAsync(HttpClient patient, int appointmentId)
    {
        var response = await patient.PostAsJsonAsync(
            $"api/appointments/{appointmentId}/invoice/payment", new { CurrencyCode = "BAM" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private async Task RefundAsync(int appointmentId)
    {
        int invoiceId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
            invoiceId = await db.Invoices
                .Where(x => x.AppointmentId == appointmentId)
                .Select(x => x.Id)
                .SingleAsync();
        }

        var admin = await _factory.GetAuthenticatedClientAsync();
        var response = await admin.PostAsync($"api/invoices/{invoiceId}/refund", null);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    /// <summary>
    /// Midnight of today in clinic time, as UTC. Always in this local month and in the last 30 days,
    /// and never in the future, so tests that count "this month" do not depend on the time they run.
    /// </summary>
    private DateTime TodayLocalMidnightUtc()
    {
        var timeZoneId = _factory.Services.GetRequiredService<IOptions<ClinicOptions>>().Value.TimeZoneId;
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        var today = ClinicDay.Today(DateTime.UtcNow, timeZone);
        return ClinicDay.ToUtcRange(today, timeZone).FromUtc;
    }

    private async Task<GetAdminDashboardQueryDto> GetAdminDashboardAsync()
    {
        var admin = await _factory.GetAuthenticatedClientAsync();
        return (await admin.GetFromJsonAsync<GetAdminDashboardQueryDto>(AdminDashboardUrl))!;
    }

    // ===== patient dashboard =====

    [Fact]
    public async Task Patient_Upcoming_OnlyOwnScheduledInNext24Hours()
    {
        var (dentistId, _) = await CreateDentistAsync();
        var patientEmail = await RegisterPatientAsync();
        var otherPatientEmail = await RegisterPatientAsync();
        var now = DateTime.UtcNow;

        var inTwoHours = await AddAppointmentAsync(patientEmail, dentistId, now.AddHours(2));
        await AddAppointmentAsync(patientEmail, dentistId, now.AddHours(3), AppointmentStatus.Cancelled);
        await AddAppointmentAsync(patientEmail, dentistId, now.AddHours(25));
        await AddAppointmentAsync(otherPatientEmail, dentistId, now.AddHours(1));

        var patient = await LoginPatientAsync(patientEmail);
        var dashboard = await patient.GetFromJsonAsync<GetPatientDashboardQueryDto>(PatientDashboardUrl);

        var upcoming = Assert.Single(dashboard!.UpcomingAppointments);
        Assert.Equal(inTwoHours, upcoming.Id);
        Assert.Equal("Dashboard Test", upcoming.DentistFullName);
        Assert.Single(upcoming.DentalServiceNames);
    }

    [Fact]
    public async Task Patient_OnlyAppointmentIn25Hours_NotUpcomingButIsNext()
    {
        var (dentistId, _) = await CreateDentistAsync();
        var patientEmail = await RegisterPatientAsync();
        var in25Hours = await AddAppointmentAsync(patientEmail, dentistId, DateTime.UtcNow.AddHours(25));

        var patient = await LoginPatientAsync(patientEmail);
        var dashboard = await patient.GetFromJsonAsync<GetPatientDashboardQueryDto>(PatientDashboardUrl);

        Assert.Empty(dashboard!.UpcomingAppointments);
        Assert.NotNull(dashboard.NextAppointment);
        Assert.Equal(in25Hours, dashboard.NextAppointment!.Id);
    }

    [Fact]
    public async Task Patient_NextAppointment_IsNearestScheduledNotCancelled()
    {
        var (dentistId, _) = await CreateDentistAsync();
        var patientEmail = await RegisterPatientAsync();
        var now = DateTime.UtcNow;

        await AddAppointmentAsync(patientEmail, dentistId, now.AddHours(30), AppointmentStatus.Cancelled);
        var nearest = await AddAppointmentAsync(patientEmail, dentistId, now.AddHours(40));
        await AddAppointmentAsync(patientEmail, dentistId, now.AddHours(50));

        var patient = await LoginPatientAsync(patientEmail);
        var dashboard = await patient.GetFromJsonAsync<GetPatientDashboardQueryDto>(PatientDashboardUrl);

        Assert.Equal(nearest, dashboard!.NextAppointment!.Id);
    }

    [Fact]
    public async Task Patient_NewPatient_EmptyDashboardOnBaseTier()
    {
        var patientEmail = await RegisterPatientAsync();

        var patient = await LoginPatientAsync(patientEmail);
        var dashboard = await patient.GetFromJsonAsync<GetPatientDashboardQueryDto>(PatientDashboardUrl);

        Assert.Empty(dashboard!.UpcomingAppointments);
        Assert.Null(dashboard.NextAppointment);
        Assert.Equal(0, dashboard.UnpaidInvoiceCount);
        Assert.NotNull(dashboard.Loyalty);
        Assert.Equal("Bronze", dashboard.Loyalty!.TierName);
        Assert.Equal(0, dashboard.Loyalty.CurrentTierMinPoints);
        Assert.Equal(0, dashboard.Loyalty.PointsBalance);
        Assert.Equal("Silver", dashboard.Loyalty.NextTierName);
        Assert.Equal(500, dashboard.Loyalty.PointsToNextTier);
    }

    [Fact]
    public async Task Patient_UnpaidCountAndPoints_AfterPayingOneOfTwoInvoices()
    {
        var (dentistId, dentist) = await CreateDentistAsync();
        var patientEmail = await RegisterPatientAsync();
        var paidId = await AddCompletedAppointmentAsync(patientEmail, dentistId, dentist);
        await AddCompletedAppointmentAsync(patientEmail, dentistId, dentist);

        var patient = await LoginPatientAsync(patientEmail);
        await PayAsync(patient, paidId);

        var dashboard = await patient.GetFromJsonAsync<GetPatientDashboardQueryDto>(PatientDashboardUrl);

        Assert.Equal(1, dashboard!.UnpaidInvoiceCount);
        Assert.Equal(50, dashboard.Loyalty!.PointsBalance);
        Assert.Equal(450, dashboard.Loyalty.PointsToNextTier);
    }

    [Fact]
    public async Task Patient_UnpaidCount_OtherPatientsInvoicesNotCounted()
    {
        var (dentistId, dentist) = await CreateDentistAsync();
        var otherPatientEmail = await RegisterPatientAsync();
        await AddCompletedAppointmentAsync(otherPatientEmail, dentistId, dentist);
        var patientEmail = await RegisterPatientAsync();

        var patient = await LoginPatientAsync(patientEmail);
        var dashboard = await patient.GetFromJsonAsync<GetPatientDashboardQueryDto>(PatientDashboardUrl);

        Assert.Equal(0, dashboard!.UnpaidInvoiceCount);
    }

    [Theory]
    [InlineData(CustomWebApplicationFactory<Program>.AdminEmail, CustomWebApplicationFactory<Program>.AdminPassword)]
    [InlineData(CustomWebApplicationFactory<Program>.DentistEmail, CustomWebApplicationFactory<Program>.DentistPassword)]
    public async Task Patient_AsNonPatient_Returns403(string email, string password)
    {
        var client = await _factory.GetAuthenticatedClientAsync(email, password);

        var response = await client.GetAsync(PatientDashboardUrl);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Patient_Anonymous_Returns401()
    {
        var response = await _factory.CreateClient().GetAsync(PatientDashboardUrl);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ===== admin dashboard =====

    [Fact]
    public async Task Admin_NetRevenue_IsPaymentsMinusRefunds()
    {
        var before = await GetAdminDashboardAsync();

        var (dentistId, dentist) = await CreateDentistAsync();
        var patientEmail = await RegisterPatientAsync();
        var first = await AddCompletedAppointmentAsync(patientEmail, dentistId, dentist);
        var second = await AddCompletedAppointmentAsync(patientEmail, dentistId, dentist, DateTime.UtcNow.AddHours(-2));
        await AddCompletedAppointmentAsync(patientEmail, dentistId, dentist, DateTime.UtcNow.AddHours(-3));

        var patient = await LoginPatientAsync(patientEmail);
        await PayAsync(patient, first);
        await PayAsync(patient, second);
        await RefundAsync(second);

        var after = await GetAdminDashboardAsync();

        // paid 2 x 50 KM, refunded 50 KM => +50 KM; the third invoice is still unpaid
        Assert.Equal(50m, after.NetRevenueThisMonthBam - before.NetRevenueThisMonthBam);
        Assert.Equal(50m, after.RevenueByMonth[^1].NetBam - before.RevenueByMonth[^1].NetBam);
        Assert.Equal(after.NetRevenueThisMonthBam, after.RevenueByMonth[^1].NetBam);
        Assert.Equal(1, after.UnpaidInvoiceCount - before.UnpaidInvoiceCount);
        Assert.Equal(1, after.PatientCount - before.PatientCount);
    }

    [Fact]
    public async Task Admin_RevenueChart_IncludesPaymentFromEarlierMonth()
    {
        var before = await GetAdminDashboardAsync();

        var (dentistId, dentist) = await CreateDentistAsync();
        var patientEmail = await RegisterPatientAsync();
        var appointmentId = await AddCompletedAppointmentAsync(patientEmail, dentistId, dentist);

        var patient = await LoginPatientAsync(patientEmail);
        await PayAsync(patient, appointmentId);

        // move the payment to the middle of the local month two months ago
        var timeZoneId = _factory.Services.GetRequiredService<IOptions<ClinicOptions>>().Value.TimeZoneId;
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        var twoMonthsAgo = ClinicDay.Today(DateTime.UtcNow, timeZone).AddMonths(-2);
        var paidAtUtc = ClinicDay.MonthToUtcRange(twoMonthsAgo.Year, twoMonthsAgo.Month, timeZone).FromUtc.AddDays(14);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
            var payment = await db.Payments
                .SingleAsync(x => x.Invoice.AppointmentId == appointmentId && x.Type == PaymentType.Payment);
            payment.PaidAtUtc = paidAtUtc;
            await db.SaveChangesAsync();
        }

        var after = await GetAdminDashboardAsync();

        // 50 KM is in the month two months ago, not in this month
        Assert.Equal(50m, after.RevenueByMonth[^3].NetBam - before.RevenueByMonth[^3].NetBam);
        Assert.Equal(0m, after.RevenueByMonth[^1].NetBam - before.RevenueByMonth[^1].NetBam);
        Assert.Equal(0m, after.NetRevenueThisMonthBam - before.NetRevenueThisMonthBam);
    }

    [Fact]
    public async Task Admin_AppointmentsThisMonth_CountedPerStatus()
    {
        var before = await GetAdminDashboardAsync();

        var (dentistId, dentist) = await CreateDentistAsync();
        var patientEmail = await RegisterPatientAsync();
        var midnight = TodayLocalMidnightUtc();
        await AddCompletedAppointmentAsync(patientEmail, dentistId, dentist, midnight);
        await AddAppointmentAsync(patientEmail, dentistId, midnight.AddMinutes(30));
        await AddAppointmentAsync(patientEmail, dentistId, midnight.AddMinutes(60), AppointmentStatus.Cancelled);

        var after = await GetAdminDashboardAsync();

        Assert.Equal(1, after.AppointmentsThisMonth.Scheduled - before.AppointmentsThisMonth.Scheduled);
        Assert.Equal(1, after.AppointmentsThisMonth.Cancelled - before.AppointmentsThisMonth.Cancelled);
        Assert.Equal(1, after.AppointmentsThisMonth.Completed - before.AppointmentsThisMonth.Completed);

        // the same three appointments are in the last 30 days of the chart
        Assert.Equal(1, after.AppointmentsByDay.Sum(x => x.Scheduled) - before.AppointmentsByDay.Sum(x => x.Scheduled));
        Assert.Equal(1, after.AppointmentsByDay.Sum(x => x.Cancelled) - before.AppointmentsByDay.Sum(x => x.Cancelled));
        Assert.Equal(1, after.AppointmentsByDay.Sum(x => x.Completed) - before.AppointmentsByDay.Sum(x => x.Completed));
    }

    [Fact]
    public async Task Admin_Charts_Have30ConsecutiveDaysAnd6Months()
    {
        var dashboard = await GetAdminDashboardAsync();

        Assert.Equal(30, dashboard.AppointmentsByDay.Count);
        for (var i = 1; i < dashboard.AppointmentsByDay.Count; i++)
            Assert.Equal(dashboard.AppointmentsByDay[i - 1].Date.AddDays(1), dashboard.AppointmentsByDay[i].Date);

        Assert.Equal(6, dashboard.RevenueByMonth.Count);
        var lastDay = dashboard.AppointmentsByDay[^1].Date;
        Assert.Equal((lastDay.Year, lastDay.Month), (dashboard.RevenueByMonth[^1].Year, dashboard.RevenueByMonth[^1].Month));
    }

    [Theory]
    [InlineData(CustomWebApplicationFactory<Program>.PatientEmail, CustomWebApplicationFactory<Program>.PatientPassword)]
    [InlineData(CustomWebApplicationFactory<Program>.DentistEmail, CustomWebApplicationFactory<Program>.DentistPassword)]
    public async Task Admin_AsNonAdmin_Returns403(string email, string password)
    {
        var client = await _factory.GetAuthenticatedClientAsync(email, password);

        var response = await client.GetAsync(AdminDashboardUrl);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
