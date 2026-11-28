using Market.Application.Modules.Billing.Invoices.Queries.GetAppointmentInvoice;
using Market.Domain.Entities.Appointments;
using Market.Domain.Entities.Billing;
using Market.Domain.Entities.Catalog;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.BillingTests.IntegrationTests;

/// <summary>
/// The invoice made on visit completion and GET api/appointments/{id}/invoice.
/// Appointments are written directly into the database (already started),
/// then completed through the API, like a real dentist would.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class AppointmentInvoiceIntegrationTests
{
    private const string DentistPassword = "Dentist123!";
    private const string PatientPassword = "Lozinka123";

    private readonly CustomWebApplicationFactory<Program> _factory;

    public AppointmentInvoiceIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private sealed record CreatedResponse(int Id);

    private static string InvoiceUrl(int id) => $"api/appointments/{id}/invoice";

    // ===== helpers =====

    private async Task<string> RegisterPatientAsync()
    {
        var client = _factory.CreateClient();
        var email = $"invoice-{Guid.NewGuid():N}@test.local";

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

    /// <summary>New dentist through the admin API. Returns his id and a client logged in as him.</summary>
    private async Task<(int Id, HttpClient Client)> CreateDentistAsync()
    {
        var admin = await _factory.GetAuthenticatedClientAsync();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
        var specializationId = await db.Specializations.Select(x => x.Id).FirstAsync();

        var email = $"invoice-dentist-{Guid.NewGuid():N}@test.local";
        var response = await admin.PostAsJsonAsync("api/dentists", new
        {
            Firstname = "Racun",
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

    /// <summary>A service with a unique name. Returns its id.</summary>
    private async Task<int> AddServiceAsync(decimal priceBam = 50m)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();

        var categoryId = await db.ServiceCategories.Select(x => x.Id).FirstAsync();
        var service = new DentalServiceEntity
        {
            CategoryId = categoryId,
            Name = $"Usluga {Guid.NewGuid():N}",
            PriceBam = priceBam,
            DurationMinutes = 30,
            IsActive = true
        };
        db.DentalServices.Add(service);
        await db.SaveChangesAsync();

        return service.Id;
    }

    /// <summary>A Scheduled appointment that started an hour ago, with the booked service at 50 KM.</summary>
    private async Task<int> AddStartedAppointmentAsync(string patientEmail, int dentistId)
    {
        var serviceId = await AddServiceAsync();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();

        var patientId = await db.Patients
            .Where(p => p.User.Email == patientEmail)
            .Select(p => p.Id)
            .SingleAsync();

        var startUtc = DateTime.UtcNow.AddHours(-1);
        var appointment = new AppointmentEntity
        {
            PatientId = patientId,
            DentistId = dentistId,
            StartUtc = startUtc,
            EndUtc = startUtc.AddMinutes(30),
            Status = AppointmentStatus.Scheduled,
            Services = new List<AppointmentServiceEntity>
            {
                new() { DentalServiceId = serviceId, PriceAtTimeBam = 50m }
            }
        };
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync();

        return appointment.Id;
    }

    /// <summary>Completes the appointment as its dentist, with the given extra services.</summary>
    private static async Task CompleteAsync(HttpClient dentist, int id, params int[] serviceIds)
    {
        var response = await dentist.PostAsJsonAsync($"api/appointments/{id}/complete", new
        {
            Findings = "Nalaz",
            Therapy = (string?)null,
            AdditionalDentalServiceIds = serviceIds
        });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    /// <summary>A completed appointment without extra services (invoice 50 KM).</summary>
    private async Task<(int Id, HttpClient Dentist, string PatientEmail)> AddCompletedAppointmentAsync()
    {
        var (dentistId, dentist) = await CreateDentistAsync();
        var patientEmail = await RegisterPatientAsync();
        var id = await AddStartedAppointmentAsync(patientEmail, dentistId);
        await CompleteAsync(dentist, id);
        return (id, dentist, patientEmail);
    }

    /// <summary>Moves the patient onto the seeded tier with the given MinPoints (earning points comes in #24).</summary>
    private async Task MovePatientToTierAsync(string patientEmail, int minPoints)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();

        var tierId = await db.LoyaltyTiers
            .Where(x => x.MinPoints == minPoints)
            .Select(x => x.Id)
            .SingleAsync();

        var account = await db.LoyaltyAccounts.SingleAsync(x => x.Patient.User.Email == patientEmail);
        account.TierId = tierId;
        await db.SaveChangesAsync();
    }

    // ===== invoice made on completion =====

    [Fact]
    public async Task Complete_CreatesUnpaidInvoice_WithAllServices()
    {
        // Arrange: booked 50 + filling twice 80 + x-ray 20.50
        var (dentistId, dentist) = await CreateDentistAsync();
        var patientEmail = await RegisterPatientAsync();
        var id = await AddStartedAppointmentAsync(patientEmail, dentistId);
        var fillingId = await AddServiceAsync(80m);
        var xRayId = await AddServiceAsync(20.50m);
        await CompleteAsync(dentist, id, fillingId, fillingId, xRayId);
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);

        // Act
        var invoice = await patient.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));

        // Assert
        Assert.NotNull(invoice);
        Assert.Equal(id, invoice!.AppointmentId);
        Assert.Equal(InvoiceStatus.Unpaid, invoice.Status);
        Assert.Equal(230.50m, invoice.SubtotalBam);
        Assert.Equal(0m, invoice.DiscountBam);
        Assert.Equal(230.50m, invoice.TotalBam);
        Assert.Equal(4, invoice.Items.Count);
        Assert.Equal(50m, invoice.Items[0].PriceBam);
        Assert.Equal(2, invoice.Items.Count(x => x.PriceBam == 80m));
    }

    [Fact]
    public async Task Complete_WithoutExtraServices_InvoiceHasOnlyBookedService()
    {
        // Without Include(Services) in the handler the booked service would be missing
        var (id, _, patientEmail) = await AddCompletedAppointmentAsync();
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);

        var invoice = await patient.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));

        Assert.Equal(50m, invoice!.SubtotalBam);
        Assert.Equal(50m, invoice.TotalBam);
        Assert.Single(invoice.Items);
    }

    [Fact]
    public async Task Complete_SilverPatient_GetsFivePercentDiscount()
    {
        // Arrange: Silver patient, booked 50 + filling 80
        var (dentistId, dentist) = await CreateDentistAsync();
        var patientEmail = await RegisterPatientAsync();
        await MovePatientToTierAsync(patientEmail, minPoints: 500);
        var id = await AddStartedAppointmentAsync(patientEmail, dentistId);
        var fillingId = await AddServiceAsync(80m);
        await CompleteAsync(dentist, id, fillingId);
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);

        // Act
        var invoice = await patient.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));

        // Assert: 5 % of 130 = 6.50
        Assert.Equal(130m, invoice!.SubtotalBam);
        Assert.Equal(5m, invoice.DiscountPercent);
        Assert.Equal("Silver", invoice.LoyaltyTierName);
        Assert.Equal(6.50m, invoice.DiscountBam);
        Assert.Equal(123.50m, invoice.TotalBam);
    }

    [Fact]
    public async Task Complete_BronzePatient_GetsNoDiscount()
    {
        // A new patient starts on the base tier (Bronze, 0 %)
        var (id, _, patientEmail) = await AddCompletedAppointmentAsync();
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);

        var invoice = await patient.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));

        Assert.Equal(0m, invoice!.DiscountPercent);
        Assert.Equal("Bronze", invoice.LoyaltyTierName);
        Assert.Equal(0m, invoice.DiscountBam);
        Assert.Equal(50m, invoice.TotalBam);
    }

    // ===== who can read it =====

    [Fact]
    public async Task GetInvoice_AsOwnDentist_Returns200()
    {
        var (id, dentist, _) = await AddCompletedAppointmentAsync();

        var response = await dentist.GetAsync(InvoiceUrl(id));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetInvoice_AsAdmin_Returns200()
    {
        var (id, _, _) = await AddCompletedAppointmentAsync();
        var admin = await _factory.GetAuthenticatedClientAsync();

        var response = await admin.GetAsync(InvoiceUrl(id));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ===== IDOR: somebody else's invoice → 404 =====

    [Fact]
    public async Task GetInvoice_OtherPatient_Returns404()
    {
        var (id, _, _) = await AddCompletedAppointmentAsync();
        var otherEmail = await RegisterPatientAsync();
        var otherPatient = await _factory.GetAuthenticatedClientAsync(otherEmail, PatientPassword);

        var response = await otherPatient.GetAsync(InvoiceUrl(id));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetInvoice_OtherDentist_Returns404()
    {
        var (id, _, _) = await AddCompletedAppointmentAsync();
        var (_, otherDentist) = await CreateDentistAsync();

        var response = await otherDentist.GetAsync(InvoiceUrl(id));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ===== no invoice → 404 =====

    [Fact]
    public async Task GetInvoice_ScheduledAppointment_Returns404()
    {
        // Own appointment, but not completed yet, so it has no invoice
        var (dentistId, _) = await CreateDentistAsync();
        var patientEmail = await RegisterPatientAsync();
        var id = await AddStartedAppointmentAsync(patientEmail, dentistId);
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);

        var response = await patient.GetAsync(InvoiceUrl(id));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetInvoice_Unknown_Returns404()
    {
        var admin = await _factory.GetAuthenticatedClientAsync();

        var response = await admin.GetAsync(InvoiceUrl(999999));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetInvoice_WithoutToken_Returns401()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync(InvoiceUrl(1));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}