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
/// PUT api/appointments/{id}/invoice/currency: the patient changes the currency of an unpaid invoice (#23).
/// POST api/appointments/{id}/invoice/payment: simulated payment, copies amount and rate from the invoice.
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
    private static string CurrencyUrl(int id) => $"api/appointments/{id}/invoice/currency";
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
    private async Task<int> AddStartedAppointmentAsync(string patientEmail, int dentistId, decimal priceBam = 50m)
    {
        var serviceId = await AddServiceAsync(priceBam);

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
                new() { DentalServiceId = serviceId, PriceAtTimeBam = priceBam }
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
    private async Task<(int Id, string PatientEmail)> AddCompletedAppointmentAsync(decimal priceAtBam = 50m)
    {
        var (dentistId, dentist) = await CreateDentistAsync();
        var patientEmail = await RegisterPatientAsync();
        var id = await AddStartedAppointmentAsync(patientEmail, dentistId, priceAtBam);
        await CompleteAsync(dentist, id);
        return (id, patientEmail);
    }

    /// <summary>Sends the payment request with the given currency.</summary>
    private static Task<HttpResponseMessage> PayAsync(HttpClient patient, int appointmentId, string currencyCode) =>
        patient.PostAsJsonAsync(PaymentUrl(appointmentId), new { CurrencyCode = currencyCode });


    /// <summary>Sends the currency change request.</summary>
    private static Task<HttpResponseMessage> ChangeCurrencyAsync(HttpClient patient, int appointmentId, string currencyCode) =>
        patient.PutAsJsonAsync(CurrencyUrl(appointmentId), new { CurrencyCode = currencyCode });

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


    private sealed record CheckoutResponse(string Url);

    /// <summary>State as text, exactly as the frontend gets it ("Open", not 2).</summary>
    private sealed record StateResponse(string State);

    private static string StripeCheckoutUrl(int id) => $"api/appointments/{id}/invoice/stripe-checkout";
    private static string StripeConfirmUrl(int id) => $"api/appointments/{id}/invoice/stripe-confirm";
    private static string StripeCancelUrl(int id) => $"api/appointments/{id}/invoice/stripe-cancel";

    /// <summary>Starts a card payment (no body) and returns the id of the fake Stripe session.</summary>
    private static async Task<string> CheckoutAsync(HttpClient patient, int appointmentId)
    {
        var response = await patient.PostAsync(StripeCheckoutUrl(appointmentId), null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<CheckoutResponse>();
        return FakeStripeGateway.SessionIdFromUrl(body!.Url);
    }

    /// <summary>Sends the confirm request (no body: the server has the session id on the invoice).</summary>
    private static Task<HttpResponseMessage> ConfirmAsync(HttpClient patient, int appointmentId) =>
        patient.PostAsync(StripeConfirmUrl(appointmentId), null);

    /// <summary>Checks 200 and returns the state from the body.</summary>
    private static async Task<string> ReadStateAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<StateResponse>())!.State;
    }

    /// <summary>A completed appointment with an unpaid invoice of 50 KM and an open card session.</summary>
    private async Task<(int Id, string PatientEmail, HttpClient Patient, string SessionId)> AddOpenCardPaymentAsync()
    {
        var (id, patientEmail) = await AddCompletedAppointmentAsync();
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);
        var sessionId = await CheckoutAsync(patient, id);
        return (id, patientEmail, patient, sessionId);
    }

    /// <summary>Payments of the appointment's invoice, read from the database.</summary>
    private async Task<List<PaymentEntity>> GetPaymentsAsync(int appointmentId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();

        return await db.Payments
            .AsNoTracking()
            .Where(p => p.Invoice.AppointmentId == appointmentId)
            .ToListAsync();
    }

    /// <summary>Another completed appointment (new dentist, invoice of 50 KM) of the same patient.</summary>
    private async Task<int> AddCompletedAppointmentForAsync(string patientEmail)
    {
        var (dentistId, dentist) = await CreateDentistAsync();
        var id = await AddStartedAppointmentAsync(patientEmail, dentistId);
        await CompleteAsync(dentist, id);
        return id;
    }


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
    public async Task Pay_AfterChangeToEur_SavesLockedAmountAndRate()
    {
        // Arrange: the patient switched the invoice to EUR before paying
        var (id, patientEmail) = await AddCompletedAppointmentAsync();
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);
        Assert.Equal(HttpStatusCode.NoContent, (await ChangeCurrencyAsync(patient, id, "EUR")).StatusCode);

        // 50 / 1.95583 = 25.5646... -> 25.56, rounded like in the currency converter
        var expectedEur = Math.Round(50m / ExchangeRateEntity.EurRateToBam, 2, MidpointRounding.AwayFromZero);

        // Act
        var response = await PayAsync(patient, id, "EUR");

        // Assert: the payment has the amount and rate that were locked on the invoice
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var invoice = await patient.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));
        Assert.Equal(InvoiceStatus.Paid, invoice!.Status);
        Assert.Equal("EUR", invoice.Payment!.CurrencyCode);
        Assert.Equal(expectedEur, invoice.Payment.Amount);
        Assert.Equal(25.56m, invoice.Payment.Amount);
        Assert.Equal(invoice.AmountInCurrency, invoice.Payment.Amount);
        Assert.Equal(50m, invoice.Payment.AmountBam);
        Assert.Equal(ExchangeRateEntity.EurRateToBam, invoice.Payment.RateToBam);
        Assert.Equal(invoice.RateValidFromUtc, invoice.Payment.RateValidFromUtc);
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


    // ===== #23: currency of the invoice =====

    [Fact]
    public async Task NewInvoice_IsInBam_WithRateOne()
    {
        // Arrange + Act: completing the visit creates the invoice
        var (id, patientEmail) = await AddCompletedAppointmentAsync();
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);

        // Assert
        var invoice = await patient.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));
        Assert.Equal("BAM", invoice!.CurrencyCode);
        Assert.Equal(invoice.TotalBam, invoice.AmountInCurrency);
        Assert.Equal(1m, invoice.RateToBam);
        Assert.Null(invoice.RateValidFromUtc);
    }

    [Fact]
    public async Task ChangeCurrency_ToEur_SavesAmountAndRate()
    {
        // Arrange
        var (id, patientEmail) = await AddCompletedAppointmentAsync();
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);

        // Act
        var response = await ChangeCurrencyAsync(patient, id, "EUR");

        // Assert: amount and rate are on the invoice, and it is still unpaid
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var invoice = await patient.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));
        Assert.Equal("EUR", invoice!.CurrencyCode);
        Assert.Equal(25.56m, invoice.AmountInCurrency);
        Assert.Equal(ExchangeRateEntity.EurRateToBam, invoice.RateToBam);
        Assert.NotNull(invoice.RateValidFromUtc);
        Assert.Equal(50m, invoice.TotalBam);
        Assert.Equal(InvoiceStatus.Unpaid, invoice.Status);
        Assert.Null(invoice.Payment);
    }

    [Fact]
    public async Task ChangeCurrency_BackToBam_AmountIsTotalAndRateOne()
    {
        // Arrange: first switched to EUR
        var (id, patientEmail) = await AddCompletedAppointmentAsync();
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);
        Assert.Equal(HttpStatusCode.NoContent, (await ChangeCurrencyAsync(patient, id, "EUR")).StatusCode);

        // Act
        var response = await ChangeCurrencyAsync(patient, id, "BAM");

        // Assert: the same values as a new invoice
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var invoice = await patient.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));
        Assert.Equal("BAM", invoice!.CurrencyCode);
        Assert.Equal(invoice.TotalBam, invoice.AmountInCurrency);
        Assert.Equal(1m, invoice.RateToBam);
        Assert.Null(invoice.RateValidFromUtc);
    }

    [Fact]
    public async Task ChangeCurrency_PaidInvoice_Returns409()
    {
        // Arrange: already paid in KM
        var (id, patientEmail) = await AddCompletedAppointmentAsync();
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);
        Assert.Equal(HttpStatusCode.Created, (await PayAsync(patient, id, "BAM")).StatusCode);

        // Act
        var response = await ChangeCurrencyAsync(patient, id, "EUR");

        // Assert: the invoice keeps the currency it was paid in
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var invoice = await patient.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));
        Assert.Equal("BAM", invoice!.CurrencyCode);
    }

    [Fact]
    public async Task ChangeCurrency_OtherPatientsInvoice_Returns404()
    {
        // Arrange: the invoice belongs to patient A, patient B tries to change it
        var (id, ownerEmail) = await AddCompletedAppointmentAsync();
        var otherEmail = await RegisterPatientAsync();
        var other = await _factory.GetAuthenticatedClientAsync(otherEmail, PatientPassword);

        // Act
        var response = await ChangeCurrencyAsync(other, id, "EUR");

        // Assert: 404 and the owner's invoice is unchanged
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var owner = await _factory.GetAuthenticatedClientAsync(ownerEmail, PatientPassword);
        var invoice = await owner.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));
        Assert.Equal("BAM", invoice!.CurrencyCode);
    }

    [Fact]
    public async Task ChangeCurrency_UnsupportedCurrency_Returns400()
    {
        // Arrange: USD exists in the database and has a rate, but is not in Clinic:PaymentCurrencies
        var (id, patientEmail) = await AddCompletedAppointmentAsync();
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);

        // Act
        var response = await ChangeCurrencyAsync(patient, id, "USD");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Pay_DifferentCurrencyThanInvoice_Returns409()
    {
        // Arrange: the invoice is in KM, but the client still shows EUR (e.g. changed in another tab)
        var (id, patientEmail) = await AddCompletedAppointmentAsync();
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);

        // Act
        var response = await PayAsync(patient, id, "EUR");

        // Assert: nothing is paid
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var invoice = await patient.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));
        Assert.Equal(InvoiceStatus.Unpaid, invoice!.Status);
        Assert.Null(invoice.Payment);


    }

    // ===== #24: loyalty points =====

    [Fact]
    public async Task Pay_8970Km_Awards89Points()
    {
        // Arrange: invoice of 89.70 KM
        var (id, patientEmail) = await AddCompletedAppointmentAsync(89.70m);
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);

        // Act
        var response = await PayAsync(patient, id, "BAM");

        // Assert: 89 points (rounded down) on both counters and on the payment
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var loyalty = await GetLoyaltyAsync(patientEmail);
        Assert.Equal(89, loyalty.PointsBalance);
        Assert.Equal(89, loyalty.LifetimePoints);

        var invoice = await patient.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));
        Assert.Equal(89, invoice!.Payment!.PointsAwarded);
    }

    [Fact]
    public async Task Pay_InEur_PointsAreFromAmountBam()
    {
        // Arrange: invoice of 89.70 KM switched to EUR (45.86 EUR)
        var (id, patientEmail) = await AddCompletedAppointmentAsync(89.70m);
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);
        Assert.Equal(HttpStatusCode.NoContent, (await ChangeCurrencyAsync(patient, id, "EUR")).StatusCode);

        // Act
        var response = await PayAsync(patient, id, "EUR");

        // Assert: 89 points from the KM amount, not 45 from the EUR amount
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var invoice = await patient.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));
        Assert.Equal("EUR", invoice!.Payment!.CurrencyCode);
        Assert.Equal(89, invoice.Payment.PointsAwarded);
        Assert.Equal(89, (await GetLoyaltyAsync(patientEmail)).LifetimePoints);
    }

    [Fact]
    public async Task Pay_ReachesSilverThreshold_TierBecomesSilver()
    {
        // Arrange: 450 points (still Bronze) and an invoice of 60 KM
        var (id, patientEmail) = await AddCompletedAppointmentAsync(60m);
        await SetPointsAsync(patientEmail, 450);
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);

        // Act
        var response = await PayAsync(patient, id, "BAM");

        // Assert: 450 + 60 = 510, over the Silver threshold (500)
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var loyalty = await GetLoyaltyAsync(patientEmail);
        Assert.Equal(510, loyalty.LifetimePoints);
        Assert.Equal("Silver", loyalty.TierName);
    }

    [Fact]
    public async Task Pay_SecondTime_Returns409_PointsUnchanged()
    {
        // Arrange: invoice of 50 KM already paid, so the patient has 50 points
        var (id, patientEmail) = await AddCompletedAppointmentAsync();
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);
        Assert.Equal(HttpStatusCode.Created, (await PayAsync(patient, id, "BAM")).StatusCode);

        // Act
        var response = await PayAsync(patient, id, "BAM");

        // Assert: the failed payment adds no points
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var loyalty = await GetLoyaltyAsync(patientEmail);
        Assert.Equal(50, loyalty.PointsBalance);
        Assert.Equal(50, loyalty.LifetimePoints);
    }

    // ===== Stripe (#73) =====

    [Fact]
    public async Task StripeCheckout_AfterChangeToEur_SessionHasLockedAmountAndReturnUrl()
    {
        // Arrange: invoice of 50 KM locked in EUR (25.56)
        var (id, patientEmail) = await AddCompletedAppointmentAsync();
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);
        Assert.Equal(HttpStatusCode.NoContent, (await ChangeCurrencyAsync(patient, id, "EUR")).StatusCode);

        // Act
        var sessionId = await CheckoutAsync(patient, id);

        // Assert: the session is for this invoice, its locked amount, and returns to this appointment
        var invoice = await patient.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));
        var session = _factory.Stripe.Get(sessionId);
        Assert.Equal(invoice!.Id, session.InvoiceId);
        Assert.Equal(25.56m, session.Amount);
        Assert.Equal("EUR", session.CurrencyCode);
        Assert.Contains($"/client/appointments/{id}/stripe-return", session.SuccessUrl);
        Assert.Contains($"/client/appointments/{id}?payment=cancelled", session.CancelUrl);

        // Checkout alone does not pay
        Assert.Equal(InvoiceStatus.Unpaid, invoice.Status);
    }

    [Fact]
    public async Task StripeCheckout_PaidInvoice_Returns409()
    {
        // Arrange
        var (id, patientEmail) = await AddCompletedAppointmentAsync();
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);
        Assert.Equal(HttpStatusCode.Created, (await PayAsync(patient, id, "BAM")).StatusCode);

        // Act
        var response = await patient.PostAsync(StripeCheckoutUrl(id), null);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task StripeCheckout_OtherPatientsInvoice_Returns404()
    {
        // Arrange
        var (id, _) = await AddCompletedAppointmentAsync();
        var otherEmail = await RegisterPatientAsync();
        var other = await _factory.GetAuthenticatedClientAsync(otherEmail, PatientPassword);

        // Act
        var response = await other.PostAsync(StripeCheckoutUrl(id), null);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task StripeConfirm_PaidSession_SavesStripePaymentAndPoints()
    {
        // Arrange: checkout, then the patient pays on the Stripe page
        var (id, patientEmail, patient, sessionId) = await AddOpenCardPaymentAsync();
        _factory.Stripe.MarkPaid(sessionId);

        // Act
        var response = await ConfirmAsync(patient, id);

        // Assert: invoice paid, payment from Stripe with the session id, 50 points
        Assert.Equal("Paid", await ReadStateAsync(response));

        var invoice = await patient.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));
        Assert.Equal(InvoiceStatus.Paid, invoice!.Status);
        Assert.False(invoice.HasStripeSession);
        Assert.Equal(50m, invoice.Payment!.Amount);
        Assert.Equal(50, invoice.Payment.PointsAwarded);

        var payment = Assert.Single(await GetPaymentsAsync(id));
        Assert.Equal(PaymentProvider.Stripe, payment.Provider);
        Assert.Equal(sessionId, payment.ProviderReference);

        var loyalty = await GetLoyaltyAsync(patientEmail);
        Assert.Equal(50, loyalty.LifetimePoints);
    }

    [Fact]
    public async Task StripeConfirm_OpenSession_ReturnsOpen_NothingSaved()
    {
        // Arrange: checkout, but the patient did not pay
        var (id, _, patient, _) = await AddOpenCardPaymentAsync();

        // Act
        var response = await ConfirmAsync(patient, id);

        // Assert
        Assert.Equal("Open", await ReadStateAsync(response));
        Assert.Empty(await GetPaymentsAsync(id));
    }

    [Fact]
    public async Task StripeConfirm_WithoutSession_ReturnsNone()
    {
        // Arrange: the patient never started a card payment
        var (id, patientEmail) = await AddCompletedAppointmentAsync();
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);

        // Act
        var response = await ConfirmAsync(patient, id);

        // Assert
        Assert.Equal("None", await ReadStateAsync(response));
        Assert.Empty(await GetPaymentsAsync(id));
    }

    [Fact]
    public async Task StripeConfirm_OtherInvoiceOfSamePatient_IsNotPaid()
    {
        // Arrange: the patient has two invoices and pays the first one on Stripe
        var (_, patientEmail, patient, sessionId) = await AddOpenCardPaymentAsync();
        var secondId = await AddCompletedAppointmentForAsync(patientEmail);
        _factory.Stripe.MarkPaid(sessionId);

        // Act
        var response = await ConfirmAsync(patient, secondId);

        // Assert: the second invoice has no session of its own
        Assert.Equal("None", await ReadStateAsync(response));
        Assert.Empty(await GetPaymentsAsync(secondId));
    }

    [Fact]
    public async Task StripeConfirm_SecondTime_OnePaymentAndPointsOnce()
    {
        // Arrange: paid and confirmed once
        var (id, patientEmail, patient, sessionId) = await AddOpenCardPaymentAsync();
        _factory.Stripe.MarkPaid(sessionId);
        Assert.Equal("Paid", await ReadStateAsync(await ConfirmAsync(patient, id)));

        // Act: the same confirm again (second click, refreshed page)
        var second = await ConfirmAsync(patient, id);

        // Assert: still one row and 50 points
        Assert.Equal("Paid", await ReadStateAsync(second));
        Assert.Single(await GetPaymentsAsync(id));
        var loyalty = await GetLoyaltyAsync(patientEmail);
        Assert.Equal(50, loyalty.LifetimePoints);
    }

    [Fact]
    public async Task StripeConfirm_InvoicePaidOtherwise_Returns409()
    {
        // Arrange
        var (id, patientEmail) = await AddCompletedAppointmentAsync();
        var patient = await _factory.GetAuthenticatedClientAsync(patientEmail, PatientPassword);
        Assert.Equal(HttpStatusCode.Created, (await PayAsync(patient, id, "BAM")).StatusCode);

        // Act
        var response = await ConfirmAsync(patient, id);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task StripeConfirm_OtherPatientsInvoice_Returns404()
    {
        // Arrange: patient A has a paid session; patient B tries to confirm it
        var (id, _, _, sessionId) = await AddOpenCardPaymentAsync();
        _factory.Stripe.MarkPaid(sessionId);

        var otherEmail = await RegisterPatientAsync();
        var other = await _factory.GetAuthenticatedClientAsync(otherEmail, PatientPassword);

        // Act
        var response = await ConfirmAsync(other, id);

        // Assert: 404 and nothing saved
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await GetPaymentsAsync(id));
    }

    // ===== saved Stripe session (#86) =====

    [Fact]
    public async Task PaidButBrowserClosed_OpeningTheInvoiceLater_SavesThePayment()
    {
        // Arrange: the patient paid on Stripe and never came back to stripe-return
        var (id, patientEmail, patient, sessionId) = await AddOpenCardPaymentAsync();
        _factory.Stripe.MarkPaid(sessionId);

        // Act: later the page loads the invoice, sees the session and asks the server to check it
        var before = await patient.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));
        var response = await ConfirmAsync(patient, id);

        // Assert
        Assert.Equal(InvoiceStatus.Unpaid, before!.Status);
        Assert.True(before.HasStripeSession);
        Assert.Equal("Paid", await ReadStateAsync(response));
        Assert.Single(await GetPaymentsAsync(id));
        Assert.Equal(50, (await GetLoyaltyAsync(patientEmail)).LifetimePoints);
    }

    [Fact]
    public async Task StripeCheckout_OpenSession_ReturnsTheSameSession()
    {
        var (id, _, patient, sessionId) = await AddOpenCardPaymentAsync();

        var secondSessionId = await CheckoutAsync(patient, id);

        Assert.Equal(sessionId, secondSessionId);
    }

    [Fact]
    public async Task StripeCheckout_SessionAlreadyPaid_Returns409_AndSavesThePayment()
    {
        var (id, _, patient, sessionId) = await AddOpenCardPaymentAsync();
        _factory.Stripe.MarkPaid(sessionId);

        var response = await patient.PostAsync(StripeCheckoutUrl(id), null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Single(await GetPaymentsAsync(id));
    }

    [Fact]
    public async Task OpenSession_ChangeCurrencyAndSimulatedPayment_Return409()
    {
        var (id, _, patient, _) = await AddOpenCardPaymentAsync();

        var change = await ChangeCurrencyAsync(patient, id, "EUR");
        var pay = await PayAsync(patient, id, "BAM");

        Assert.Equal(HttpStatusCode.Conflict, change.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, pay.StatusCode);
        Assert.Empty(await GetPaymentsAsync(id));

        var invoice = await patient.GetFromJsonAsync<GetAppointmentInvoiceQueryDto>(InvoiceUrl(id));
        Assert.Equal("BAM", invoice!.CurrencyCode);
    }

    [Fact]
    public async Task PaidSession_SimulatedPayment_Returns409_OnlyCardPaymentIsSaved()
    {
        // The patient paid on Stripe and clicks "Pay" in another tab
        var (id, _, patient, sessionId) = await AddOpenCardPaymentAsync();
        _factory.Stripe.MarkPaid(sessionId);

        var response = await PayAsync(patient, id, "BAM");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var payment = Assert.Single(await GetPaymentsAsync(id));
        Assert.Equal(PaymentProvider.Stripe, payment.Provider);
    }

    [Fact]
    public async Task ExpiredSession_CurrencyCanBeChanged_AndNewSessionHasNewAmount()
    {
        var (id, _, patient, oldSessionId) = await AddOpenCardPaymentAsync();
        _factory.Stripe.MarkExpired(oldSessionId);

        var change = await ChangeCurrencyAsync(patient, id, "EUR");
        var newSessionId = await CheckoutAsync(patient, id);

        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        Assert.NotEqual(oldSessionId, newSessionId);
        Assert.Equal(25.56m, _factory.Stripe.Get(newSessionId).Amount);
    }

    [Fact]
    public async Task StripeCancel_OpenSession_ClosesIt_AndInvoiceCanBePaidOtherwise()
    {
        var (id, _, patient, sessionId) = await AddOpenCardPaymentAsync();

        var cancel = await patient.PostAsync(StripeCancelUrl(id), null);
        var pay = await PayAsync(patient, id, "BAM");

        Assert.Equal("None", await ReadStateAsync(cancel));
        Assert.True(_factory.Stripe.Get(sessionId).IsExpired);
        Assert.Equal(HttpStatusCode.Created, pay.StatusCode);
    }

    [Fact]
    public async Task StripeCancel_SessionAlreadyPaid_ReturnsPaid_AndSavesThePayment()
    {
        var (id, _, patient, sessionId) = await AddOpenCardPaymentAsync();
        _factory.Stripe.MarkPaid(sessionId);

        var response = await patient.PostAsync(StripeCancelUrl(id), null);

        Assert.Equal("Paid", await ReadStateAsync(response));
        Assert.Single(await GetPaymentsAsync(id));
    }

    [Fact]
    public async Task StripeCancel_OtherPatientsInvoice_Returns404_AndSessionStaysOpen()
    {
        var (id, _, _, sessionId) = await AddOpenCardPaymentAsync();
        var otherEmail = await RegisterPatientAsync();
        var other = await _factory.GetAuthenticatedClientAsync(otherEmail, PatientPassword);

        var response = await other.PostAsync(StripeCancelUrl(id), null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.False(_factory.Stripe.Get(sessionId).IsExpired);
    }

    [Fact]
    public async Task Invoice_ChangedInTwoTabsAtTheSameMoment_SecondSaveFails()
    {
        // Arrange: two requests have read the same invoice
        var (id, _) = await AddCompletedAppointmentAsync();
        using var firstScope = _factory.Services.CreateScope();
        using var secondScope = _factory.Services.CreateScope();
        var firstDb = firstScope.ServiceProvider.GetRequiredService<DatabaseContext>();
        var secondDb = secondScope.ServiceProvider.GetRequiredService<DatabaseContext>();
        var first = await firstDb.Invoices.SingleAsync(x => x.AppointmentId == id);
        var second = await secondDb.Invoices.SingleAsync(x => x.AppointmentId == id);

        // Act: the first one starts a card payment, the second one changes the currency
        first.StripeSessionId = "cs_test_first";
        first.Version = Guid.NewGuid();
        await firstDb.SaveChangesAsync();

        second.CurrencyCode = "EUR";
        second.Version = Guid.NewGuid();

        // Assert
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => secondDb.SaveChangesAsync());
    }
}
