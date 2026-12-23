using Market.Application.Modules.Auth.Commands.Register;
using Market.Domain.Entities.Appointments;
using Market.Domain.Entities.Catalog;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Market.Tests.SettingsTests.IntegrationTests;

/// <summary>
/// Clinic settings (#85): GET and PUT api/clinic-settings, and the cancellation deadline read from the database.
/// The settings row is shared by all tests, so every test puts it back to 24 hours at the end (DisposeAsync).
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ClinicSettingsIntegrationTests : IAsyncLifetime
{
    private const string Url = "api/clinic-settings";
    private const int DefaultHours = 24;

    private readonly CustomWebApplicationFactory<Program> _factory;

    public ClinicSettingsIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => SetHoursInDatabaseAsync(DefaultHours);

    private sealed record SettingsResponse(int CancellationMinHoursBefore);

    // ===== helpers =====

    private async Task SetHoursInDatabaseAsync(int hours)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
        var settings = await db.ClinicSettings.SingleAsync();
        settings.CancellationMinHoursBefore = hours;
        await db.SaveChangesAsync();
    }

    private static Task<HttpResponseMessage> PutAsync(HttpClient client, int hours) =>
        client.PutAsJsonAsync(Url, new { cancellationMinHoursBefore = hours });

    private async Task SetHoursAsAdminAsync(int hours)
    {
        var admin = await _factory.GetAuthenticatedClientAsync();
        var response = await PutAsync(admin, hours);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static async Task<int> GetHoursAsync(HttpClient client)
    {
        var response = await client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SettingsResponse>())!.CancellationMinHoursBefore;
    }

    /// <summary>
    /// New patient with a scheduled appointment that starts in the given number of hours.
    /// Returns the patient's client and the appointment id.
    /// </summary>
    private async Task<(HttpClient Client, int AppointmentId)> CreatePatientWithAppointmentAsync(int startsInHours)
    {
        var client = _factory.CreateClient();
        var email = $"clinic-settings-{Guid.NewGuid():N}@test.local";

        var response = await client.PostAsJsonAsync("api/auth/register", new
        {
            Firstname = "Test",
            Lastname = "Pacijent",
            Email = email,
            Password = "Lozinka123",
            Address = "Titova 10",
            City = "Sarajevo"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var tokens = await response.Content.ReadFromJsonAsync<RegisterCommandDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();

        var startUtc = DateTime.UtcNow.AddHours(startsInHours);
        var appointment = new AppointmentEntity
        {
            PatientId = await db.Patients.Where(x => x.User.Email == email).Select(x => x.Id).SingleAsync(),
            DentistId = await db.Dentists
                .Where(x => x.User.Email == CustomWebApplicationFactory<Program>.DentistEmail)
                .Select(x => x.Id)
                .SingleAsync(),
            StartUtc = startUtc,
            EndUtc = startUtc.AddMinutes(30),
            Status = AppointmentStatus.Scheduled,
            Services = new List<AppointmentServiceEntity>
            {
                new()
                {
                    PriceAtTimeBam = 50m,
                    DentalService = new DentalServiceEntity
                    {
                        CategoryId = await db.ServiceCategories.Select(x => x.Id).FirstAsync(),
                        Name = $"Usluga {Guid.NewGuid():N}",
                        PriceBam = 50m,
                        DurationMinutes = 30,
                        IsActive = true
                    }
                }
            }
        };
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync();

        return (client, appointment.Id);
    }

    // ===== GET =====

    [Theory]
    [InlineData(CustomWebApplicationFactory<Program>.AdminEmail, CustomWebApplicationFactory<Program>.AdminPassword)]
    [InlineData(CustomWebApplicationFactory<Program>.DentistEmail, CustomWebApplicationFactory<Program>.DentistPassword)]
    [InlineData(CustomWebApplicationFactory<Program>.PatientEmail, CustomWebApplicationFactory<Program>.PatientPassword)]
    public async Task Get_AnyRole_ReturnsSeededValue(string email, string password)
    {
        var client = await _factory.GetAuthenticatedClientAsync(email, password);

        Assert.Equal(DefaultHours, await GetHoursAsync(client));
    }

    [Fact]
    public async Task Get_WithoutToken_Returns401()
    {
        var response = await _factory.CreateClient().GetAsync(Url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ===== PUT =====

    [Theory]
    [InlineData(1)]
    [InlineData(48)]
    [InlineData(168)]
    public async Task Put_AsAdmin_Returns204_AndSavesValue(int hours)
    {
        var admin = await _factory.GetAuthenticatedClientAsync();

        var response = await PutAsync(admin, hours);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(hours, await GetHoursAsync(admin));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(169)]
    public async Task Put_OutOfRange_Returns400_AndNothingChanges(int hours)
    {
        var admin = await _factory.GetAuthenticatedClientAsync();

        var response = await PutAsync(admin, hours);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(DefaultHours, await GetHoursAsync(admin));
    }

    [Theory]
    [InlineData(CustomWebApplicationFactory<Program>.DentistEmail, CustomWebApplicationFactory<Program>.DentistPassword)]
    [InlineData(CustomWebApplicationFactory<Program>.PatientEmail, CustomWebApplicationFactory<Program>.PatientPassword)]
    public async Task Put_AsNonAdmin_Returns403_AndNothingChanges(string email, string password)
    {
        var client = await _factory.GetAuthenticatedClientAsync(email, password);

        var response = await PutAsync(client, 48);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(DefaultHours, await GetHoursAsync(client));
    }

    [Fact]
    public async Task Put_WithoutToken_Returns401()
    {
        var response = await PutAsync(_factory.CreateClient(), 48);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ===== the deadline from the database is used (also for appointments that are already booked) =====

    [Fact]
    public async Task Cancel_30hBefore_Returns409With48h_And204With24h()
    {
        var (client, id) = await CreatePatientWithAppointmentAsync(startsInHours: 30);

        await SetHoursAsAdminAsync(48);
        var tooLate = await client.PostAsync($"api/appointments/{id}/cancel", null);

        await SetHoursAsAdminAsync(24);
        var allowed = await client.PostAsync($"api/appointments/{id}/cancel", null);

        Assert.Equal(HttpStatusCode.Conflict, tooLate.StatusCode);
        Assert.Contains("48 h", await tooLate.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
    }

    [Fact]
    public async Task Reschedule_30hBefore_With48h_Returns409()
    {
        var (client, id) = await CreatePatientWithAppointmentAsync(startsInHours: 30);
        await SetHoursAsAdminAsync(48);

        var response = await client.PostAsJsonAsync($"api/appointments/{id}/reschedule",
            new { StartUtc = DateTime.UtcNow.Date.AddDays(7).AddHours(9) });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("48 h", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task RescheduleFreeSlots_30hBefore_Returns409With48h_And200With24h()
    {
        var (client, id) = await CreatePatientWithAppointmentAsync(startsInHours: 30);
        var url = $"api/appointments/{id}/free-slots?fromDate={DateTime.UtcNow.AddDays(7):yyyy-MM-dd}";

        await SetHoursAsAdminAsync(48);
        var tooLate = await client.GetAsync(url);

        await SetHoursAsAdminAsync(24);
        var allowed = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.Conflict, tooLate.StatusCode);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }
}
