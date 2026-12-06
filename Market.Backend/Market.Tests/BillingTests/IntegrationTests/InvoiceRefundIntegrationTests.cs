using Market.Application.Common;
using Market.Application.Modules.Billing.Invoices.Queries.GetAppointmentInvoice;
using Market.Application.Modules.Billing.Invoices.Queries.List;
using Market.Domain.Entities.Appointments;
using Market.Domain.Entities.Billing;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Finance;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.BillingTests.IntegrationTests;

/// <summary>
/// POST api/invoices/{id}/refund: the admin refunds a paid invoice (#26).
/// GET api/invoices: admin list of paid and refunded invoices.
/// The invoice is made by completing the appointment through the API (50 KM, no discount).
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class InvoiceRefundIntegrationTests
{
    private const string DentistPassword = "Dentist123!";
    private const string PatientPassword = "Lozinka123";
    private const string ListUrl = "api/invoices";

    private readonly CustomWebApplicationFactory<Program> _factory;

    public InvoiceRefundIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private sealed record CreatedResponse(int Id);
    private sealed record CheckoutResponse(string Url);

    private static string InvoiceUrl(int appointmentId) => $"api/appointments/{appointmentId}/invoice";
    private static string RefundUrl(int invoiceId) => $"api/invoices/{invoiceId}/refund";

    // ===== helpers =====

    private async Task<string> RegisterPatientAsync(string firstname = "Test")
    {
        var client = _factory.CreateClient();
        var email = $"refund-{Guid.NewGuid():N}@test.local";

        var response = await client.PostAsJsonAsync("api/auth/register", new
        {
            Firstname = firstname,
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

        var email = $"refund-dentist-{Guid.NewGuid():N}@test.local";
        var response = await admin.PostAsJsonAsync("api/dentists", new
        {
            Firstname = "Povrat",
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

    /// <summary>A Scheduled appointment that started an hour ago, with one service at the given price.</summary>
    private async Task<int> AddStartedAppointmentAsync(string patientEmail, int dentistId, decimal priceBam)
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
                new() { DentalService = service, PriceAtTimeBam = priceBam }
            }
        };
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync();

        return appointment.Id;
    }

    /// <summary>A completed appointment of the patient with an unpaid invoice. Returns the appointment id.</summary>
    private async Task<int> AddCompletedAppointmentForAsync(string patientEmail, decimal priceBam = 50m)
    {
        var (dentistId, dentist) = await CreateDentistAsync();
        var id = await AddStartedAppointmentAsync(patientEmail, dentistId, priceBam);

        var response = await dentist.PostAsJsonAsync($"api/appointments/{id}/complete", new
        {
            Findings = "Nalaz",
            Therapy = (string?)null,
            AdditionalDentalServiceIds = Array.Empty<int>()
        });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        return id;
    }

    /// <summary>New patient with one completed appointment. Returns the appointment id, the email and a patient client.</summary>
    private async Task<(int AppointmentId, string PatientEmail, HttpClient Patient)> AddCompletedAppointmentAsync(decimal priceBam = 50m)
    {
        var patientEmail = await RegisterPatientAsync();
        var id = await AddCompletedAppointmentForAsync(patientEmail, priceBam);
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);
        return (id, patientEmail, patient);
    }

    /// <summary>Simulated payment in the given currency (the invoice is switched first when it is not BAM).</summary>
    private static async Task PayAsync(HttpClient patient, int appointmentId, string currencyCode = "BAM")
    {
        if (currencyCode != "BAM")
        {
            var change = await patient.PutAsJsonAsync($"{InvoiceUrl(appointmentId)}/currency", new { CurrencyCode = currencyCode });
            Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        }

        var response = await patient.PostAsJsonAsync($"{InvoiceUrl(appointmentId)}/payment", new { CurrencyCode = currencyCode });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    /// <summary>Card payment through the fake Stripe: checkout, pay on "Stripe", confirm. Returns the session id.</summary>
    private async Task<string> PayWithStripeAsync(HttpClient patient, int appointmentId)
    {
        var checkout = await patient.PostAsync($"{InvoiceUrl(appointmentId)}/stripe-checkout", null);
        Assert.Equal(HttpStatusCode.OK, checkout.StatusCode);
        var url = (await checkout.Content.ReadFromJsonAsync<CheckoutResponse>())!.Url;
        var sessionId = FakeStripeGateway.SessionIdFromUrl(url);

        _factory.Stripe.MarkPaid(sessionId);

        var confirm = await patient.PostAsJsonAsync($"{InvoiceUrl(appointmentId)}/stripe-confirm", new { SessionId = sessionId });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);

        return sessionId;
    }

    /// <summary>The invoice as the patient sees it.</summary>
    private static async Task<GetAppointmentInvoiceQueryDto> GetInvoiceAsync(HttpClient patient, int appointmentId) =>
        (await patient.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(appointmentId)))!;

    /// <summary>Sends the refund request as admin.</summary>
    private async Task<HttpResponseMessage> RefundAsync(int invoiceId)
    {
        var admin = await _factory.GetAuthenticatedClientAsync();
        return await admin.PostAsync(RefundUrl(invoiceId), null);
    }

    /// <summary>Payments and refunds of the appointment's invoice, read from the database.</summary>
    private async Task<List<PaymentEntity>> GetPaymentsAsync(int appointmentId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();

        return await db.Payments
            .AsNoTracking()
            .Where(p => p.Invoice.AppointmentId == appointmentId)
            .ToListAsync();
    }

    /// <summary>Points and tier name of the patient's loyalty account, read from the database.</summary>
    private async Task<(int PointsBalance, int LifetimePoints, string TierName)> GetLoyaltyAsync(string patientEmail)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();

        var account = await db.LoyaltyAccounts
            .Where(a => a.Patient.User.Email == patientEmail)
            .Select(a => new { a.PointsBalance, a.LifetimePoints, TierName = a.Tier.Name })
            .SingleAsync();

        return (account.PointsBalance, account.LifetimePoints, account.TierName);
    }

    /// <summary>Sets the patient's points directly in the database. The tier is not changed.</summary>
    private async Task SetPointsAsync(string patientEmail, int points)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();

        var account = await db.LoyaltyAccounts.SingleAsync(a => a.Patient.User.Email == patientEmail);
        account.PointsBalance = points;
        account.LifetimePoints = points;
        await db.SaveChangesAsync();
    }

    // ===== refund =====

    [Fact]
    public async Task Refund_PaidInEur_SavesRefundWithSameRate_AndTakesBackPoints()
    {
        // Arrange: 50 KM paid in EUR (25.56), so the patient has 50 points
        var (id, patientEmail, patient) = await AddCompletedAppointmentAsync();
        await PayAsync(patient, id, "EUR");
        var invoiceId = (await GetInvoiceAsync(patient, id)).Id;

        // Act
        var response = await RefundAsync(invoiceId);

        // Assert: invoice refunded, the patient sees the refund
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var invoice = await GetInvoiceAsync(patient, id);
        Assert.Equal(InvoiceStatus.Refunded, invoice.Status);
        Assert.NotNull(invoice.Payment);
        Assert.NotNull(invoice.Refund);
        Assert.Equal("EUR", invoice.Refund!.CurrencyCode);
        Assert.Equal(25.56m, invoice.Refund.Amount);
        Assert.Equal(50, invoice.Refund.PointsReversed);

        // The refund row copies amount and rate from the payment
        var rows = await GetPaymentsAsync(id);
        var payment = Assert.Single(rows, p => p.Type == PaymentType.Payment);
        var refund = Assert.Single(rows, p => p.Type == PaymentType.Refund);
        Assert.Equal(payment.CurrencyCode, refund.CurrencyCode);
        Assert.Equal(payment.Amount, refund.Amount);
        Assert.Equal(payment.AmountBam, refund.AmountBam);
        Assert.Equal(ExchangeRateEntity.EurRateToBam, refund.RateToBam);
        Assert.Equal(payment.RateValidFromUtc, refund.RateValidFromUtc);
        Assert.Equal(PaymentProvider.Simulated, refund.Provider);
        Assert.Null(refund.ProviderReference);
        Assert.Equal(-50, refund.PointsAwarded);

        // The points are gone
        var loyalty = await GetLoyaltyAsync(patientEmail);
        Assert.Equal(0, loyalty.PointsBalance);
        Assert.Equal(0, loyalty.LifetimePoints);
    }

    [Fact]
    public async Task Refund_FallsBelowSilverThreshold_TierDropsToBronze()
    {
        // Arrange: 480 points + invoice of 60 KM = 540 (Silver)
        var (id, patientEmail, patient) = await AddCompletedAppointmentAsync(60m);
        await SetPointsAsync(patientEmail, 480);
        await PayAsync(patient, id);
        Assert.Equal("Silver", (await GetLoyaltyAsync(patientEmail)).TierName);
        var invoiceId = (await GetInvoiceAsync(patient, id)).Id;

        // Act
        var response = await RefundAsync(invoiceId);

        // Assert: 540 - 60 = 480, under the Silver threshold (500)
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var loyalty = await GetLoyaltyAsync(patientEmail);
        Assert.Equal(480, loyalty.LifetimePoints);
        Assert.Equal("Bronze", loyalty.TierName);
    }

    [Fact]
    public async Task Refund_SecondTime_Returns409_PointsTakenOnce()
    {
        // Arrange: 50 points from the payment, plus 100 from before, refunded once
        var (id, patientEmail, patient) = await AddCompletedAppointmentAsync();
        await SetPointsAsync(patientEmail, 100);
        await PayAsync(patient, id);
        var invoiceId = (await GetInvoiceAsync(patient, id)).Id;
        Assert.Equal(HttpStatusCode.NoContent, (await RefundAsync(invoiceId)).StatusCode);

        // Act
        var response = await RefundAsync(invoiceId);

        // Assert: one refund row, points taken back only once (150 - 50)
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Single(await GetPaymentsAsync(id), p => p.Type == PaymentType.Refund);
        Assert.Equal(100, (await GetLoyaltyAsync(patientEmail)).LifetimePoints);
    }

    [Fact]
    public async Task Refund_UnpaidInvoice_Returns409()
    {
        // Arrange: completed, but not paid
        var (id, _, patient) = await AddCompletedAppointmentAsync();
        var invoiceId = (await GetInvoiceAsync(patient, id)).Id;

        // Act
        var response = await RefundAsync(invoiceId);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Empty(await GetPaymentsAsync(id));
        Assert.Equal(InvoiceStatus.Unpaid, (await GetInvoiceAsync(patient, id)).Status);
    }

    [Fact]
    public async Task Refund_UnknownInvoice_Returns404()
    {
        // Act
        var response = await RefundAsync(int.MaxValue);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(CustomWebApplicationFactory<Program>.DentistEmail, CustomWebApplicationFactory<Program>.DentistPassword)]
    [InlineData(CustomWebApplicationFactory<Program>.PatientEmail, CustomWebApplicationFactory<Program>.PatientPassword)]
    public async Task Refund_AsNonAdmin_Returns403(string email, string password)
    {
        // Arrange: a paid invoice
        var (id, _, patient) = await AddCompletedAppointmentAsync();
        await PayAsync(patient, id);
        var invoiceId = (await GetInvoiceAsync(patient, id)).Id;
        var client = await _factory.GetAuthenticatedClientAsync(email, password);

        // Act
        var response = await client.PostAsync(RefundUrl(invoiceId), null);

        // Assert: still paid
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(InvoiceStatus.Paid, (await GetInvoiceAsync(patient, id)).Status);
    }

    [Fact]
    public async Task Refund_StripePayment_RefundsOnStripe_AndSavesRefundId()
    {
        // Arrange: paid with a card
        var (id, patientEmail, patient) = await AddCompletedAppointmentAsync();
        var sessionId = await PayWithStripeAsync(patient, id);
        var invoiceId = (await GetInvoiceAsync(patient, id)).Id;

        // Act
        var response = await RefundAsync(invoiceId);

        // Assert: refunded on Stripe, and the Stripe refund id is saved
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var stripeRefundId = _factory.Stripe.Get(sessionId).RefundId;
        Assert.NotNull(stripeRefundId);

        var refund = Assert.Single(await GetPaymentsAsync(id), p => p.Type == PaymentType.Refund);
        Assert.Equal(PaymentProvider.Stripe, refund.Provider);
        Assert.Equal(stripeRefundId, refund.ProviderReference);

        Assert.Equal(InvoiceStatus.Refunded, (await GetInvoiceAsync(patient, id)).Status);
        Assert.Equal(0, (await GetLoyaltyAsync(patientEmail)).LifetimePoints);
    }

    [Fact]
    public async Task Refund_StripeRefuses_Returns409_NothingSaved()
    {
        // Arrange: paid with a card, but Stripe will refuse the refund
        var (id, patientEmail, patient) = await AddCompletedAppointmentAsync();
        var sessionId = await PayWithStripeAsync(patient, id);
        _factory.Stripe.FailRefund(sessionId);
        var invoiceId = (await GetInvoiceAsync(patient, id)).Id;

        // Act
        var response = await RefundAsync(invoiceId);

        // Assert: no refund row, invoice still paid, points kept
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Single(await GetPaymentsAsync(id));
        Assert.Equal(InvoiceStatus.Paid, (await GetInvoiceAsync(patient, id)).Status);
        Assert.Equal(50, (await GetLoyaltyAsync(patientEmail)).LifetimePoints);
    }

    // ===== list =====

    [Theory]
    [InlineData(CustomWebApplicationFactory<Program>.DentistEmail, CustomWebApplicationFactory<Program>.DentistPassword)]
    [InlineData(CustomWebApplicationFactory<Program>.PatientEmail, CustomWebApplicationFactory<Program>.PatientPassword)]
    public async Task List_AsNonAdmin_Returns403(string email, string password)
    {
        // Arrange
        var client = await _factory.GetAuthenticatedClientAsync(email, password);

        // Act
        var response = await client.GetAsync(ListUrl);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task List_SearchByPatientName_ReturnsPaidAndRefunded_NewestFirst()
    {
        // Arrange: one patient with a unique name and three invoices: paid, refunded, unpaid
        var firstname = $"Lista{Guid.NewGuid():N}"[..20];
        var patientEmail = await RegisterPatientAsync(firstname);
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);

        var paidId = await AddCompletedAppointmentForAsync(patientEmail);
        await PayAsync(patient, paidId);

        var refundedId = await AddCompletedAppointmentForAsync(patientEmail);
        await PayAsync(patient, refundedId, "EUR");
        Assert.Equal(HttpStatusCode.NoContent, (await RefundAsync((await GetInvoiceAsync(patient, refundedId)).Id)).StatusCode);

        var unpaidId = await AddCompletedAppointmentForAsync(patientEmail);

        var admin = await _factory.GetAuthenticatedClientAsync();

        // Act: part of the name, in lower case
        var page = await admin.GetFromJsonAsync<PageResult<ListInvoiceQueryDto>>($"{ListUrl}?search={firstname.ToLower()}");

        // Assert: the unpaid invoice is not listed; newest invoice first
        Assert.NotNull(page);
        Assert.Equal(2, page!.TotalItems);
        Assert.DoesNotContain(page.Items, x => x.AppointmentId == unpaidId);

        Assert.Equal(refundedId, page.Items[0].AppointmentId);
        Assert.Equal(InvoiceStatus.Refunded, page.Items[0].Status);
        Assert.Equal("EUR", page.Items[0].PaymentCurrencyCode);
        Assert.Equal(25.56m, page.Items[0].PaymentAmount);
        Assert.Equal(PaymentProvider.Simulated, page.Items[0].Provider);
        Assert.Equal($"{firstname} Pacijent", page.Items[0].PatientFullName);

        Assert.Equal(paidId, page.Items[1].AppointmentId);
        Assert.Equal(InvoiceStatus.Paid, page.Items[1].Status);
        Assert.Equal(50m, page.Items[1].TotalBam);
    }

    [Fact]
    public async Task List_FilterRefunded_ReturnsOnlyRefunded()
    {
        // Arrange: a paid and a refunded invoice of the same patient
        var firstname = $"Filter{Guid.NewGuid():N}"[..20];
        var patientEmail = await RegisterPatientAsync(firstname);
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);

        var paidId = await AddCompletedAppointmentForAsync(patientEmail);
        await PayAsync(patient, paidId);

        var refundedId = await AddCompletedAppointmentForAsync(patientEmail);
        await PayAsync(patient, refundedId);
        Assert.Equal(HttpStatusCode.NoContent, (await RefundAsync((await GetInvoiceAsync(patient, refundedId)).Id)).StatusCode);

        var admin = await _factory.GetAuthenticatedClientAsync();

        // Act
        var page = await admin.GetFromJsonAsync<PageResult<ListInvoiceQueryDto>>($"{ListUrl}?search={firstname}&status=Refunded");

        // Assert
        var item = Assert.Single(page!.Items);
        Assert.Equal(refundedId, item.AppointmentId);
    }

    [Fact]
    public async Task List_FilterUnpaid_Returns400()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();

        // Act
        var response = await admin.GetAsync($"{ListUrl}?status=Unpaid");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
