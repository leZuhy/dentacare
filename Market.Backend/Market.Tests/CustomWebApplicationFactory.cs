using Market.Application.Abstractions;
using Market.Application.Modules.Auth.Commands.Login;
using Market.Shared.Constants;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Market.Tests;

public class CustomWebApplicationFactory<TProgram> : WebApplicationFactory<Program>
{
    // Seeded accounts (see DynamicDataSeeder)
    public const string AdminEmail = "admin@dentacare.local";
    public const string AdminPassword = "Admin123!";
    public const string DentistEmail = "dentist@dentacare.local";
    public const string DentistPassword = "Dentist123!";
    public const string PatientEmail = "patient@dentacare.local";
    public const string PatientPassword = "Patient123!";

    /// <summary>
    /// JWT signing key used only by integration tests. appsettings.json has an empty key on purpose
    /// (the real key comes from appsettings.Development.json or the environment), so tests supply their own.
    /// </summary>
    private const string TestJwtKey = "INTEGRATION_TESTS_ONLY_KEY_0123456789_ABCDEFGHIJ";

    /// <summary>
    /// Frontend address for links in emails (appsettings.json has it empty; there is no appsettings.IntegrationTests.json).
    /// </summary>
    public const string FrontendBaseUrl = "http://localhost:4200";

    /// <summary>
    /// Stripe return addresses (appsettings.json has them empty). The Stripe gateway itself is replaced in tests.
    /// </summary>
    public const string StripeSuccessUrl =
        "http://localhost:4200/client/appointments/{APPOINTMENT_ID}/stripe-return";
    public const string StripeCancelUrl = "http://localhost:4200/client/appointments/{APPOINTMENT_ID}?payment=cancelled";

    /// <summary>
    /// Every email the API "sends" during the tests (e.g. the password reset link).
    /// </summary>
    public CapturingEmailSender Emails { get; } = new();

    /// <summary>
    /// Stripe without Stripe: every Checkout Session is kept in memory (see <see cref="FakeStripeGateway"/>).
    /// </summary>
    public FakeStripeGateway Stripe { get; } = new();

    // Access token per account, so every test does not have to log in again
    private readonly Dictionary<string, string> _cachedTokens = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentNames.IntegrationTests);

        // UseSetting (not ConfigureAppConfiguration): the value is visible already while Program.cs
        // registers services, and AddAPI stops the startup when Jwt:Key is missing.
        builder.UseSetting("Jwt:Key", TestJwtKey);
        builder.UseSetting("Frontend:BaseUrl", FrontendBaseUrl);
        builder.UseSetting("Stripe:SuccessUrl", StripeSuccessUrl);
        builder.UseSetting("Stripe:CancelUrl", StripeCancelUrl);

        // All tests come from one address and log in many times, so the limit is high here (see AuthRateLimitIntegrationTests)
        builder.UseSetting("AuthRateLimit:PermitLimit", "100000");

        // ConfigureTestServices runs after Program.cs registrations, so it replaces LoggingEmailSender.
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);
            services.RemoveAll<IStripeGateway>();
            services.AddSingleton<IStripeGateway>(Stripe);
        });
    }

    /// <summary>
    /// HTTP client with a Bearer token of the given seeded account (admin by default).
    /// </summary>
    public async Task<HttpClient> GetAuthenticatedClientAsync(
        string email = AdminEmail,
        string password = AdminPassword)
    {
        var client = CreateClient();
        if (!_cachedTokens.TryGetValue(email, out var token))
        {
            var loginRequest = new
            {
                Email = email,
                Password = password
            };

            var response = await client.PostAsJsonAsync("api/auth/login", loginRequest);
            response.EnsureSuccessStatusCode();

            var loginResponse = await response.Content.ReadFromJsonAsync<LoginCommandDto>()
                ?? throw new InvalidOperationException("Login response is empty.");

            token = loginResponse.AccessToken;
            _cachedTokens[email] = token;
        }
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
