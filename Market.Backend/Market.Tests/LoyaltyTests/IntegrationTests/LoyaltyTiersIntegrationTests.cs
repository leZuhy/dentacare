using Market.Application.Modules.Loyalty.Common;
using Market.Domain.Entities.Billing;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.LoyaltyTests.IntegrationTests;

/// <summary>
/// Loyalty tiers are managed by the Admin only. The seeded tiers (Bronze 0/0 %, Silver 500/5 %, Gold 1500/10 %)
/// are in the shared database, so every test that creates a tier uses its own fixed points and discount,
/// growing together, so that the "higher tier, higher discount" rule holds in any test order.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class LoyaltyTiersIntegrationTests
{
    private readonly CustomWebApplicationFactory<Program> _factory;

    public LoyaltyTiersIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    // Bronze from StaticDataSeeder (HasData, fixed Id)
    private const int BaseTierId = 1;

    private sealed record CreatedResponse(int Id);

    private static Task<HttpResponseMessage> PostTierAsync(HttpClient client, int minPoints, decimal discountPercent)
    {
        var unique = Guid.NewGuid().ToString("N")[..8];

        return client.PostAsJsonAsync("api/loyalty-tiers", new
        {
            Name = $"Nivo {unique}",
            MinPoints = minPoints,
            DiscountPercent = discountPercent
        });
    }

    [Fact]
    public async Task Create_ValidTier_Returns201()
    {
        // Arrange
        var client = await _factory.GetAuthenticatedClientAsync();

        // Act
        var response = await PostTierAsync(client, 100_000, 20m);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Create_SmallerDiscountThanGold_Returns400()
    {
        // Arrange
        var client = await _factory.GetAuthenticatedClientAsync();

        // Act: more points than Gold (1500), but a smaller discount than its 10 %
        var response = await PostTierAsync(client, 200_000, 8m);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Delete_BaseTier_Returns409()
    {
        // Arrange
        var client = await _factory.GetAuthenticatedClientAsync();

        // Act
        var response = await client.DeleteAsync($"api/loyalty-tiers/{BaseTierId}");

        // Assert: every new patient gets the base tier, so it can't be deleted
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_Tier_ThenGetReturns404()
    {
        // Arrange
        var client = await _factory.GetAuthenticatedClientAsync();
        var createResponse = await PostTierAsync(client, 300_000, 30m);
        createResponse.EnsureSuccessStatusCode();
        var tier = await createResponse.Content.ReadFromJsonAsync<CreatedResponse>();

        // Act
        var deleteResponse = await client.DeleteAsync($"api/loyalty-tiers/{tier!.Id}");

        // Assert: deleted without an error, and it no longer exists
        deleteResponse.EnsureSuccessStatusCode();
        var getResponse = await client.GetAsync($"api/loyalty-tiers/{tier.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async Task Delete_TierUsedByLoyaltyAccount_Returns409()
    {
        // Arrange: our own tier, so the seeded ones stay untouched
        var client = await _factory.GetAuthenticatedClientAsync();
        var createResponse = await PostTierAsync(client, 400_000, 35m);
        createResponse.EnsureSuccessStatusCode();
        var tier = await createResponse.Content.ReadFromJsonAsync<CreatedResponse>();

        // a new patient (starts on the base tier)...
        var email = $"loyalty-{Guid.NewGuid():N}@test.local";
        var registerResponse = await _factory.CreateClient().PostAsJsonAsync("api/auth/register", new
        {
            Firstname = "Lejla",
            Lastname = "Kovač",
            Email = email,
            Password = "Lozinka123"
        });
        registerResponse.EnsureSuccessStatusCode();

        // ...moved onto our tier directly in the database (earning points comes in a later issue)
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
            var account = await db.LoyaltyAccounts.SingleAsync(a => a.Patient.User.Email == email);
            account.TierId = tier!.Id;
            await db.SaveChangesAsync();
        }

        // Act
        var response = await client.DeleteAsync($"api/loyalty-tiers/{tier.Id}");

        // Assert: a loyalty account uses the tier
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData(CustomWebApplicationFactory<Program>.DentistEmail, CustomWebApplicationFactory<Program>.DentistPassword)]
    [InlineData(CustomWebApplicationFactory<Program>.PatientEmail, CustomWebApplicationFactory<Program>.PatientPassword)]
    public async Task List_AsNonAdmin_Returns403(string email, string password)
    {
        // Arrange
        var client = await _factory.GetAuthenticatedClientAsync(email, password);

        // Act
        var response = await client.GetAsync("api/loyalty-tiers");

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ===== recalculation of patients' tiers (#87) =====

    /// <summary>New patient with the given points, still on the base tier. Returns the email.</summary>
    private async Task<string> AddPatientWithPointsAsync(int points)
    {
        var email = $"loyalty-{Guid.NewGuid():N}@test.local";
        var response = await _factory.CreateClient().PostAsJsonAsync("api/auth/register", new
        {
            Firstname = "Lejla",
            Lastname = "Test",
            Email = email,
            Password = "Lozinka123"
        });
        response.EnsureSuccessStatusCode();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
        var account = await db.LoyaltyAccounts.SingleAsync(a => a.Patient.User.Email == email);
        account.PointsBalance = points;
        account.LifetimePoints = points;
        await db.SaveChangesAsync();

        return email;
    }

    private async Task<(int TierId, int LifetimePoints, Guid Version)> GetAccountAsync(string email)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
        var account = await db.LoyaltyAccounts.AsNoTracking().SingleAsync(a => a.Patient.User.Email == email);
        return (account.TierId, account.LifetimePoints, account.Version);
    }

    private static Task<HttpResponseMessage> PutTierAsync(HttpClient client, int id, int minPoints, decimal discountPercent) =>
        client.PutAsJsonAsync($"api/loyalty-tiers/{id}", new
        {
            Name = $"Nivo {Guid.NewGuid().ToString("N")[..8]}",
            MinPoints = minPoints,
            DiscountPercent = discountPercent
        });

    private static async Task<int> CreateTierAsync(HttpClient client, int minPoints, decimal discountPercent)
    {
        var response = await PostTierAsync(client, minPoints, discountPercent);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CreatedResponse>())!.Id;
    }

    [Fact]
    public async Task Create_NewTier_PatientWithEnoughPoints_IsMovedToIt()
    {
        // Arrange
        var client = await _factory.GetAuthenticatedClientAsync();
        var email = await AddPatientWithPointsAsync(510_000);

        // Act
        var tierId = await CreateTierAsync(client, 500_000, 36m);

        // Assert: moved to the new tier, the points stay the same
        var account = await GetAccountAsync(email);
        Assert.Equal(tierId, account.TierId);
        Assert.Equal(510_000, account.LifetimePoints);
    }

    [Fact]
    public async Task Update_Threshold_MovesPatientsDownAndUp()
    {
        // Arrange: the patient is on the tier from 600 000 points
        var client = await _factory.GetAuthenticatedClientAsync();
        var email = await AddPatientWithPointsAsync(620_000);
        var tierId = await CreateTierAsync(client, 600_000, 37m);
        Assert.Equal(tierId, (await GetAccountAsync(email)).TierId);

        // Act + Assert: a higher threshold, the patient no longer has enough points
        (await PutTierAsync(client, tierId, 650_000, 37m)).EnsureSuccessStatusCode();
        Assert.NotEqual(tierId, (await GetAccountAsync(email)).TierId);

        // Act + Assert: a lower threshold, the patient is back on the tier right away
        (await PutTierAsync(client, tierId, 610_000, 37m)).EnsureSuccessStatusCode();
        var account = await GetAccountAsync(email);
        Assert.Equal(tierId, account.TierId);
        Assert.Equal(620_000, account.LifetimePoints);
    }

    [Fact]
    public async Task Update_OnlyNameAndDiscount_DoesNotTouchAccounts()
    {
        // Arrange
        var client = await _factory.GetAuthenticatedClientAsync();
        var tierId = await CreateTierAsync(client, 700_000, 38m);
        var email = await AddPatientWithPointsAsync(0);
        var before = await GetAccountAsync(email);

        // Act
        (await PutTierAsync(client, tierId, 700_000, 38.5m)).EnsureSuccessStatusCode();

        // Assert
        Assert.Equal(before.Version, (await GetAccountAsync(email)).Version);
    }

    [Fact]
    public async Task Points_TwoPaymentsAtTheSameMoment_SecondSaveFails_AndRetryKeepsAllPoints()
    {
        // Arrange: two requests have read the same account with 100 points
        var email = await AddPatientWithPointsAsync(100);
        int patientId;

        using (var firstScope = _factory.Services.CreateScope())
        using (var secondScope = _factory.Services.CreateScope())
        {
            var firstDb = firstScope.ServiceProvider.GetRequiredService<DatabaseContext>();
            var secondDb = secondScope.ServiceProvider.GetRequiredService<DatabaseContext>();
            patientId = await firstDb.Patients.Where(p => p.User.Email == email).Select(p => p.Id).SingleAsync();

            await new LoyaltyPointsService(firstDb)
                .AwardForPaymentAsync(patientId, new PaymentEntity { AmountBam = 50m }, CancellationToken.None);
            await new LoyaltyPointsService(secondDb)
                .AwardForPaymentAsync(patientId, new PaymentEntity { AmountBam = 30m }, CancellationToken.None);

            // Act + Assert: the first one is saved, the second one is not
            await firstDb.SaveChangesAsync();
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => secondDb.SaveChangesAsync());
        }

        Assert.Equal(150, (await GetAccountAsync(email)).LifetimePoints);

        // The patient tries again: now it reads 150
        using (var retryScope = _factory.Services.CreateScope())
        {
            var db = retryScope.ServiceProvider.GetRequiredService<DatabaseContext>();
            await new LoyaltyPointsService(db)
                .AwardForPaymentAsync(patientId, new PaymentEntity { AmountBam = 30m }, CancellationToken.None);
            await db.SaveChangesAsync();
        }

        Assert.Equal(180, (await GetAccountAsync(email)).LifetimePoints);
    }
}
