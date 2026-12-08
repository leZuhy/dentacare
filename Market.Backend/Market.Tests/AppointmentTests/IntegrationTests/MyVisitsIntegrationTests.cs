using Market.Application.Common;
using Market.Application.Modules.Appointments.Queries.GetMyById;
using Market.Application.Modules.Appointments.Queries.ListMy;
using Market.Application.Modules.Billing.Invoices.Queries.GetAppointmentInvoice;
using Market.Application.Modules.Billing.Invoices.Queries.ListMy;
using Market.Domain.Entities.Appointments;
using Market.Domain.Entities.Billing;
using Market.Domain.Entities.Catalog;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.AppointmentTests.IntegrationTests;

/// <summary>
/// #34: findings on GET api/appointments/my/{id} and the patient's invoices (GET api/invoices/my).
/// Appointments are written directly into the database (already started),
/// then completed through the API, which also creates the invoice (50 KM, no discount).
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class MyVisitsIntegrationTests
{
    private const string DentistPassword = "Dentist123!";
    private const string PatientPassword = "Lozinka123";
    private const string MyInvoicesUrl = "api/invoices/my";

    private readonly CustomWebApplicationFactory<Program> _factory;

    public MyVisitsIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private sealed record CreatedResponse(int Id);

    private static string DetailsUrl(int id) => $"api/appointments/my/{id}";
    private static string InvoiceUrl(int id) => $"api/appointments/{id}/invoice";

    // ===== helpers =====

    private async Task<string> RegisterPatientAsync()
    {
        var client = _factory.CreateClient();
        var email = $"visits-{Guid.NewGuid():N}@test.local";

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

        var email = $"visits-dentist-{Guid.NewGuid():N}@test.local";
        var response = await admin.PostAsJsonAsync("api/dentists", new
        {
            Firstname = "Posjeta",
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

    /// <summary>A Scheduled appointment that started an hour ago, with one service at 50 KM.</summary>
    private async Task<int> AddStartedAppointmentAsync(string patientEmail, int dentistId)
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
                new() { DentalService = service, PriceAtTimeBam = 50m }
            }
        };
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync();

        return appointment.Id;
    }

    /// <summary>Completes the appointment as its dentist (creates findings and the invoice).</summary>
    private static async Task CompleteAsync(HttpClient dentist, int id, string findings = "Karijes na 36", string? therapy = "Plomba")
    {
        var response = await dentist.PostAsJsonAsync($"api/appointments/{id}/complete", new
        {
            Findings = findings,
            Therapy = therapy,
            AdditionalDentalServiceIds = Array.Empty<int>()
        });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    /// <summary>A patient with the given number of completed appointments at one dentist. Ids are in completion order.</summary>
    private async Task<(string PatientEmail, HttpClient Patient, int DentistId, List<int> AppointmentIds)>
        AddPatientWithCompletedAsync(int count)
    {
        var (dentistId, dentist) = await CreateDentistAsync();
        var patientEmail = await RegisterPatientAsync();

        var ids = new List<int>();
        for (var i = 0; i < count; i++)
        {
            var id = await AddStartedAppointmentAsync(patientEmail, dentistId);
            await CompleteAsync(dentist, id);
            ids.Add(id);
        }

        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);
        return (patientEmail, patient, dentistId, ids);
    }

    private static async Task PayAsync(HttpClient patient, int appointmentId)
    {
        var response = await patient.PostAsJsonAsync(
            $"api/appointments/{appointmentId}/invoice/payment", new { CurrencyCode = "BAM" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // ===== findings on appointment details =====

    [Fact]
    public async Task GetMyById_Completed_ReturnsMedicalRecord()
    {
        var (_, patient, _, ids) = await AddPatientWithCompletedAsync(1);

        var details = await patient.GetFromJsonAsync<GetMyAppointmentByIdQueryDto>(DetailsUrl(ids[0]));

        Assert.NotNull(details!.MedicalRecord);
        Assert.Equal("Karijes na 36", details.MedicalRecord!.Findings);
        Assert.Equal("Plomba", details.MedicalRecord.Therapy);
        Assert.True(details.MedicalRecord.CompletedAtUtc > DateTime.UtcNow.AddMinutes(-5));
    }

    [Fact]
    public async Task GetMyById_CompletedWithoutTherapy_TherapyIsNull()
    {
        var (dentistId, dentist) = await CreateDentistAsync();
        var patientEmail = await RegisterPatientAsync();
        var id = await AddStartedAppointmentAsync(patientEmail, dentistId);
        await CompleteAsync(dentist, id, findings: "Sve uredu", therapy: null);
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);

        var details = await patient.GetFromJsonAsync<GetMyAppointmentByIdQueryDto>(DetailsUrl(id));

        Assert.Equal("Sve uredu", details!.MedicalRecord!.Findings);
        Assert.Null(details.MedicalRecord.Therapy);
    }

    [Fact]
    public async Task GetMyById_Scheduled_MedicalRecordIsNull()
    {
        var (dentistId, _) = await CreateDentistAsync();
        var patientEmail = await RegisterPatientAsync();
        var id = await AddStartedAppointmentAsync(patientEmail, dentistId);
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);

        var details = await patient.GetFromJsonAsync<GetMyAppointmentByIdQueryDto>(DetailsUrl(id));

        Assert.Equal(AppointmentStatus.Scheduled, details!.Status);
        Assert.Null(details.MedicalRecord);
    }

    // ===== GET api/invoices/my =====

    [Fact]
    public async Task MyInvoices_ReturnsOnlyOwn_NewestFirst()
    {
        // Arrange: two invoices for this patient, one for somebody else
        var (_, patient, _, ids) = await AddPatientWithCompletedAsync(2);
        var (_, _, _, otherIds) = await AddPatientWithCompletedAsync(1);

        // Act
        var page = await patient.GetFromJsonAsync<PageResult<ListMyInvoiceQueryDto>>(MyInvoicesUrl);

        // Assert
        Assert.Equal(2, page!.TotalItems);
        Assert.Equal(new[] { ids[1], ids[0] }, page.Items.Select(x => x.AppointmentId));
        Assert.DoesNotContain(page.Items, x => x.AppointmentId == otherIds[0]);

        var first = page.Items[0];
        Assert.Equal("Posjeta Test", first.DentistFullName);
        Assert.Equal(50m, first.TotalBam);
        Assert.Equal("BAM", first.CurrencyCode);
        Assert.Equal(50m, first.AmountInCurrency);
        Assert.Equal(InvoiceStatus.Unpaid, first.Status);
    }

    [Fact]
    public async Task MyInvoices_FilterByStatus_ReturnsOnlyThatStatus()
    {
        var (_, patient, _, ids) = await AddPatientWithCompletedAsync(2);
        await PayAsync(patient, ids[0]);

        var paid = await patient.GetFromJsonAsync<PageResult<ListMyInvoiceQueryDto>>($"{MyInvoicesUrl}?status=Paid");
        var unpaid = await patient.GetFromJsonAsync<PageResult<ListMyInvoiceQueryDto>>($"{MyInvoicesUrl}?status=Unpaid");

        Assert.Equal(ids[0], Assert.Single(paid!.Items).AppointmentId);
        Assert.Equal(InvoiceStatus.Paid, paid.Items[0].Status);
        Assert.Equal(ids[1], Assert.Single(unpaid!.Items).AppointmentId);
    }

    [Fact]
    public async Task MyInvoices_Paging_ReturnsRequestedPage()
    {
        var (_, patient, _, ids) = await AddPatientWithCompletedAsync(3);

        var page = await patient.GetFromJsonAsync<PageResult<ListMyInvoiceQueryDto>>(
            $"{MyInvoicesUrl}?paging.page=2&paging.pageSize=2");

        // Newest first: page 1 = ids[2], ids[1]; page 2 = ids[0]
        Assert.Equal(3, page!.TotalItems);
        Assert.Equal(2, page.TotalPages);
        Assert.Equal(ids[0], Assert.Single(page.Items).AppointmentId);
    }

    [Theory]
    [InlineData("9")]
    [InlineData("abc")]
    public async Task MyInvoices_InvalidStatus_Returns400(string status)
    {
        var (_, patient, _, _) = await AddPatientWithCompletedAsync(0);

        var response = await patient.GetAsync($"{MyInvoicesUrl}?status={status}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task MyInvoices_AsDentist_Returns403()
    {
        var (_, dentist) = await CreateDentistAsync();

        var response = await dentist.GetAsync(MyInvoicesUrl);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task MyInvoices_AsAdmin_Returns403()
    {
        var admin = await _factory.GetAuthenticatedClientAsync();

        var response = await admin.GetAsync(MyInvoicesUrl);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task MyInvoices_WithoutToken_Returns401()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync(MyInvoicesUrl);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ===== deleted dentist doesn't hide the visit =====

    [Fact]
    public async Task DeletedDentist_PatientStillSeesVisitsInvoicesAndFindings()
    {
        // Arrange: completed (unpaid) visit, then the admin deletes the dentist
        var (_, patient, dentistId, ids) = await AddPatientWithCompletedAsync(1);
        var admin = await _factory.GetAuthenticatedClientAsync();
        var delete = await admin.DeleteAsync($"api/dentists/{dentistId}");
        delete.EnsureSuccessStatusCode();

        // Act
        var list = await patient.GetFromJsonAsync<PageResult<ListMyInvoiceQueryDto>>(MyInvoicesUrl);
        var appointments = await patient.GetFromJsonAsync<PageResult<ListMyAppointmentsQueryDto>>(
            "api/appointments/my?period=Past");
        var detailsResponse = await patient.GetAsync(DetailsUrl(ids[0]));
        var invoiceResponse = await patient.GetAsync(InvoiceUrl(ids[0]));

        // Assert: both lists, the details (with findings) and the invoice card all still work
        var item = Assert.Single(list!.Items);
        Assert.Equal("Posjeta Test", item.DentistFullName);

        var appointment = Assert.Single(appointments!.Items);
        Assert.Equal(ids[0], appointment.Id);
        Assert.Equal("Posjeta Test", appointment.DentistFullName);
        Assert.Equal(50m, appointment.TotalPriceBam);

        Assert.Equal(HttpStatusCode.OK, detailsResponse.StatusCode);
        var details = await detailsResponse.Content.ReadFromJsonAsync<GetMyAppointmentByIdQueryDto>();
        Assert.Equal("Posjeta Test", details!.DentistFullName);
        Assert.NotNull(details.MedicalRecord);

        Assert.Equal(HttpStatusCode.OK, invoiceResponse.StatusCode);
        var invoice = await invoiceResponse.Content.ReadFromJsonAsync<GetAppointmentInvoiceQueryDto>();
        Assert.Equal(InvoiceStatus.Unpaid, invoice!.Status);
        Assert.Single(invoice.Items);
    }
}
