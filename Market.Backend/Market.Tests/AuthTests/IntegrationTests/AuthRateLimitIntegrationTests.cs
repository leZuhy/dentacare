using Market.Shared.Dtos;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.AuthTests.IntegrationTests;

/// <summary>
/// Login, register and forgot-password allow 5 requests per minute from one address.
/// The other tests run with a high limit, so this one starts the API again with the real one.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class AuthRateLimitIntegrationTests
{
    private readonly CustomWebApplicationFactory<Program> _factory;

    public AuthRateLimitIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Login_SixthRequestInAMinute_Returns429_AndOtherActionsStillWork()
    {
        // Arrange
        using var api = _factory.WithWebHostBuilder(b => b.UseSetting("AuthRateLimit:PermitLimit", "5"));
        var client = api.CreateClient();
        var wrongLogin = new { Email = "nobody@test.local", Password = "Pogresna123" };

        // Act + Assert: the first five are normal wrong logins
        for (var i = 0; i < 5; i++)
        {
            var response = await client.PostAsJsonAsync("api/auth/login", wrongLogin);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        // The sixth one does not even reach the password check
        var sixth = await client.PostAsJsonAsync("api/auth/login", wrongLogin);
        Assert.Equal(HttpStatusCode.TooManyRequests, sixth.StatusCode);
        var error = await sixth.Content.ReadFromJsonAsync<ErrorDto>();
        Assert.Equal("rate_limit.exceeded", error!.Code);

        // Every action has its own counter
        var forgotPassword = await client.PostAsJsonAsync("api/auth/forgot-password", new { wrongLogin.Email });
        Assert.Equal(HttpStatusCode.NoContent, forgotPassword.StatusCode);
    }
}
