using Market.Domain.Entities.Identity;
using Market.Shared.Dtos;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.SettingsTests.IntegrationTests;

/// <summary>
/// User settings (#31): GET and PUT api/settings/me.
/// Every test registers its own patient, so settings are not mixed with other tests.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class UserSettingsIntegrationTests
{
    private const string Url = "api/settings/me";
    private const string PatientPassword = "Lozinka123";

    private readonly CustomWebApplicationFactory<Program> _factory;

    public UserSettingsIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    /// <summary>Theme as text, exactly as the frontend gets it ("Dark", not 2).</summary>
    private sealed record SettingsResponse(string Theme, string Language);

    // ===== helpers =====

    /// <summary>New patient through registration. Returns the email and a client logged in as him.</summary>
    private async Task<(string Email, HttpClient Client)> RegisterPatientAsync()
    {
        var email = $"settings-{Guid.NewGuid():N}@test.local";

        var response = await _factory.CreateClient().PostAsJsonAsync("api/auth/register", new
        {
            Firstname = "Test",
            Lastname = "Postavke",
            Email = email,
            Password = PatientPassword,
            Address = "Titova 10",
            City = "Sarajevo"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var client = await _factory.GetAuthenticatedClientAsync(email, PatientPassword);
        return (email, client);
    }

    private static async Task<SettingsResponse> GetSettingsAsync(HttpClient client)
    {
        var response = await client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SettingsResponse>())!;
    }

    private static async Task SaveSettingsAsync(HttpClient client, string theme, string language)
    {
        var response = await client.PutAsJsonAsync(Url, new { theme, language });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    /// <summary>All settings rows of the user, read directly from the database.</summary>
    private async Task<List<UserSettingsEntity>> GetRowsAsync(string email)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
        return await db.UserSettings.AsNoTracking().Where(x => x.User.Email == email).ToListAsync();
    }

    // ===== GET =====

    [Fact]
    public async Task Get_WithoutSavedSettings_ReturnsDefaultAndSavesNothing()
    {
        var (email, client) = await RegisterPatientAsync();

        var settings = await GetSettingsAsync(client);

        Assert.Equal(new SettingsResponse("System", "bs"), settings);
        Assert.Empty(await GetRowsAsync(email));
    }

    // ===== PUT =====

    [Fact]
    public async Task Put_ThenGet_ReturnsSavedSettings()
    {
        var (_, client) = await RegisterPatientAsync();

        await SaveSettingsAsync(client, "Dark", "en");

        Assert.Equal(new SettingsResponse("Dark", "en"), await GetSettingsAsync(client));
    }

    [Fact]
    public async Task Put_SecondTime_ChangesTheSameRow()
    {
        var (email, client) = await RegisterPatientAsync();

        await SaveSettingsAsync(client, "Dark", "en");
        var firstRow = Assert.Single(await GetRowsAsync(email));

        await SaveSettingsAsync(client, "Light", "bs");
        var secondRow = Assert.Single(await GetRowsAsync(email));

        Assert.Equal(firstRow.Id, secondRow.Id);
        Assert.Equal(ThemePreference.Light, secondRow.Theme);
        Assert.Equal("bs", secondRow.Language);
    }

    [Fact]
    public async Task Put_OneUser_DoesNotChangeOtherUser()
    {
        var (_, firstClient) = await RegisterPatientAsync();
        var (_, secondClient) = await RegisterPatientAsync();
        await SaveSettingsAsync(secondClient, "Light", "bs");

        await SaveSettingsAsync(firstClient, "Dark", "en");

        Assert.Equal(new SettingsResponse("Dark", "en"), await GetSettingsAsync(firstClient));
        Assert.Equal(new SettingsResponse("Light", "bs"), await GetSettingsAsync(secondClient));
    }

    [Theory]
    [InlineData(CustomWebApplicationFactory<Program>.AdminEmail, CustomWebApplicationFactory<Program>.AdminPassword)]
    [InlineData(CustomWebApplicationFactory<Program>.DentistEmail, CustomWebApplicationFactory<Program>.DentistPassword)]
    [InlineData(CustomWebApplicationFactory<Program>.PatientEmail, CustomWebApplicationFactory<Program>.PatientPassword)]
    public async Task PutAndGet_WorkForEveryRole(string email, string password)
    {
        var client = await _factory.GetAuthenticatedClientAsync(email, password);

        await SaveSettingsAsync(client, "Dark", "en");

        Assert.Equal(new SettingsResponse("Dark", "en"), await GetSettingsAsync(client));
    }

    // ===== validation =====

    public static TheoryData<object> InvalidThemes => new()
    {
        new { theme = "Blue", language = "bs" },
        new { theme = 99, language = "bs" },
        new { language = "bs" } // theme not sent
    };

    [Theory]
    [MemberData(nameof(InvalidThemes))]
    public async Task Put_InvalidTheme_Returns400AndSavesNothing(object body)
    {
        var (email, client) = await RegisterPatientAsync();

        var response = await client.PutAsJsonAsync(Url, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await GetRowsAsync(email));
    }

    [Theory]
    [InlineData("de")]
    [InlineData("")]
    public async Task Put_InvalidLanguage_Returns400OnLanguageField(string language)
    {
        var (email, client) = await RegisterPatientAsync();

        var response = await client.PutAsJsonAsync(Url, new { theme = "Dark", language });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorDto>();
        Assert.Equal("language", Assert.Single(error!.Errors!).Field);
        Assert.Empty(await GetRowsAsync(email));
    }

    // ===== without a token =====

    [Fact]
    public async Task Get_Anonymous_Returns401()
    {
        var response = await _factory.CreateClient().GetAsync(Url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Put_Anonymous_Returns401()
    {
        var response = await _factory.CreateClient().PutAsJsonAsync(Url, new { theme = "Dark", language = "bs" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
