using Market.Application.Modules.Billing.Invoices.Queries.GetAppointmentInvoice;
using Market.Domain.Entities.Appointments;
using Market.Domain.Entities.Billing;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Finance;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.BillingTests.IntegrationTests;

/// <summary>
/// POST api/appointments/{id}/invoice/payment: simulated payment in KM or EUR.
/// The invoice is made by completing the appointment through the API (50 KM, no discount).
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class InvoicePaymentIntegrationTests
{
    private const string DentistPassword = "Dentist123!";
    private const string PatientPassword = "Lozinka123";

    private readonly CustomWebApplicationFactory<Program> _factory;

    public InvoicePaymentIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private sealed record CreatedResponse(int Id);

    private static string InvoiceUrl(int id) => $"api/appointments/{id}/invoice";
    private static string PaymentUrl(int id) => $"api/appointments/{id}/invoice/payment";

    // ===== helpers =====

    private async Task<string> RegisterPatientAsync()
    {
        var client = _factory.CreateClient();
        var email = $"payment-{Guid.NewGuid():N}@test.local";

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

        var email = $"payment-dentist-{Guid.NewGuid():N}@test.local";
        var response = await admin.PostAsJsonAsync("api/dentists", new
        {
            Firstname = "Placanje",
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

    /// <summary>Completes the appointment as its dentist, without extra services.</summary>
    private static async Task CompleteAsync(HttpClient dentist, int id)
    {
        var response = await dentist.PostAsJsonAsync($"api/appointments/{id}/complete", new
        {
            Findings = "Nalaz",
            Therapy = (string?)null,
            AdditionalDentalServiceIds = Array.Empty<int>()
        });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    /// <summary>A completed appointment with an unpaid invoice of 50 KM. Returns its id and the patient's email.</summary>
    private async Task<(int Id, string PatientEmail)> AddCompletedAppointmentAsync()
    {
        var (dentistId, dentist) = await CreateDentistAsync();
        var patientEmail = await RegisterPatientAsync();
        var id = await AddStartedAppointmentAsync(patientEmail, dentistId);
        await CompleteAsync(dentist, id);
        return (id, patientEmail);
    }

    /// <summary>Sends the payment request with the given currency.</summary>
    private static Task<HttpResponseMessage> PayAsync(HttpClient patient, int appointmentId, string currencyCode) =>
        patient.PostAsJsonAsync(PaymentUrl(appointmentId), new { CurrencyCode = currencyCode });

    // ===== tests =====

    [Fact]
    public async Task Pay_InBam_InvoiceIsPaid_WithoutRateDate()
    {
        // Arrange
        var (id, patientEmail) = await AddCompletedAppointmentAsync();
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);

        // Act
        var response = await PayAsync(patient, id, "BAM");

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<CreatedResponse>();
        Assert.True(created!.Id > 0);

        var invoice = await patient.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));
        Assert.Equal(InvoiceStatus.Paid, invoice!.Status);
        Assert.NotNull(invoice.Payment);
        Assert.Equal("BAM", invoice.Payment!.CurrencyCode);
        Assert.Equal(50m, invoice.Payment.Amount);
        Assert.Equal(50m, invoice.Payment.AmountBam);
        Assert.Equal(1m, invoice.Payment.RateToBam);
        Assert.Null(invoice.Payment.RateValidFromUtc);
    }

    [Fact]
    public async Task Pay_InEur_SavesConvertedAmountAndRate()
    {
        // Arrange
        var (id, patientEmail) = await AddCompletedAppointmentAsync();
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);

        // 50 / 1.95583 = 25.5646... -> 25.56, rounded like in the currency converter
        var expectedEur = Math.Round(50m / ExchangeRateEntity.EurRateToBam, 2, MidpointRounding.AwayFromZero);

        // Act
        var response = await PayAsync(patient, id, "EUR");

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var invoice = await patient.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));
        Assert.Equal(InvoiceStatus.Paid, invoice!.Status);
        Assert.Equal("EUR", invoice.Payment!.CurrencyCode);
        Assert.Equal(expectedEur, invoice.Payment.Amount);
        Assert.Equal(25.56m, invoice.Payment.Amount);
        Assert.Equal(50m, invoice.Payment.AmountBam);
        Assert.Equal(ExchangeRateEntity.EurRateToBam, invoice.Payment.RateToBam);
        Assert.NotNull(invoice.Payment.RateValidFromUtc);
    }

    [Fact]
    public async Task Pay_SecondTime_Returns409()
    {
        // Arrange: already paid in KM
        var (id, patientEmail) = await AddCompletedAppointmentAsync();
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);
        Assert.Equal(HttpStatusCode.Created, (await PayAsync(patient, id, "BAM")).StatusCode);

        // Act
        var response = await PayAsync(patient, id, "EUR");

        // Assert: still the first payment
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var invoice = await patient.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));
        Assert.Equal("BAM", invoice!.Payment!.CurrencyCode);
    }

    [Fact]
    public async Task Pay_OtherPatientsInvoice_Returns404()
    {
        // Arrange: the invoice belongs to patient A, patient B tries to pay it
        var (id, ownerEmail) = await AddCompletedAppointmentAsync();
        var otherEmail = await RegisterPatientAsync();
        var other = await _factory.GetAuthenticatedClientAsync(otherEmail, PatientPassword);

        // Act
        var response = await PayAsync(other, id, "BAM");

        // Assert: 404 and the invoice is still unpaid
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var owner = await _factory.GetAuthenticatedClientAsync(ownerEmail, PatientPassword);
        var invoice = await owner.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));
        Assert.Equal(InvoiceStatus.Unpaid, invoice!.Status);
        Assert.Null(invoice.Payment);
    }

    [Fact]
    public async Task Pay_UnsupportedCurrency_Returns400()
    {
        // Arrange: USD exists in the database and has a rate, but is not in Clinic:PaymentCurrencies
        var (id, patientEmail) = await AddCompletedAppointmentAsync();
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);

        // Act
        var response = await PayAsync(patient, id, "USD");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Pay_AppointmentWithoutInvoice_Returns404()
    {
        // Arrange: own appointment, started but not completed, so it has no invoice
        var (dentistId, _) = await CreateDentistAsync();
        var patientEmail = await RegisterPatientAsync();
        var id = await AddStartedAppointmentAsync(patientEmail, dentistId);
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);

        // Act
        var response = await PayAsync(patient, id, "BAM");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}