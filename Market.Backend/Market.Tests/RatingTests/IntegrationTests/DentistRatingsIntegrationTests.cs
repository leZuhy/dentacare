using Market.Application.Common;
using Market.Application.Modules.Public.Queries.ListDentistRatings;
using Market.Application.Modules.Public.Queries.ListDentists;
using Market.Application.Modules.Ratings.DentistRatings.Queries.GetByAppointment;
using Market.Application.Modules.Ratings.DentistRatings.Queries.ListMy;
using Market.Domain.Entities.Appointments;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.RatingTests.IntegrationTests;

/// <summary>
/// Dentist ratings (#28): PUT/GET api/appointments/{id}/rating, the average in the public dentist list,
/// GET api/public/dentists/{id}/ratings and GET api/ratings/my.
/// Appointments are written directly into the database, already in the wanted status.
/// Every test makes its own dentist, so averages are not mixed with other tests.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class DentistRatingsIntegrationTests
{
    private const string DentistPassword = "Dentist123!";
    private const string PatientPassword = "Lozinka123";

    private readonly CustomWebApplicationFactory<Program> _factory;

    public DentistRatingsIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private sealed record CreatedResponse(int Id);

    private static string RatingUrl(int appointmentId) => $"api/appointments/{appointmentId}/rating";
    private static string PublicRatingsUrl(int dentistId) => $"api/public/dentists/{dentistId}/ratings";
    private const string MyRatingsUrl = "api/ratings/my";

    // ===== helpers =====

    /// <summary>New patient through registration. Returns the email and a client logged in as him.</summary>
    private async Task<(string Email, HttpClient Client)> RegisterPatientAsync(
        string firstname = "Test", string lastname = "Pacijent")
    {
        var email = $"rating-{Guid.NewGuid():N}@test.local";

        var response = await _factory.CreateClient().PostAsJsonAsync("api/auth/register", new
        {
            Firstname = firstname,
            Lastname = lastname,
            Email = email,
            Password = PatientPassword,
            Address = "Titova 10",
            City = "Sarajevo"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var client = await _factory.GetAuthenticatedClientAsync(email, PatientPassword);
        return (email, client);
    }

    /// <summary>New dentist with a unique last name (for search). Returns his id, last name and a client logged in as him.</summary>
    private async Task<(int Id, string Lastname, HttpClient Client)> CreateDentistAsync()
    {
        var admin = await _factory.GetAuthenticatedClientAsync();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
        var specializationId = await db.Specializations.Select(x => x.Id).FirstAsync();

        var email = $"rating-dentist-{Guid.NewGuid():N}@test.local";
        var lastname = $"Ocjena{Guid.NewGuid():N}"[..14];
        var response = await admin.PostAsJsonAsync("api/dentists", new
        {
            Firstname = "Ocjena",
            Lastname = lastname,
            Email = email,
            Password = DentistPassword,
            SpecializationId = specializationId
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var id = (await response.Content.ReadFromJsonAsync<CreatedResponse>())!.Id;
        var client = await _factory.GetAuthenticatedClientAsync(email, DentistPassword);
        return (id, lastname, client);
    }

    /// <summary>An appointment of the patient with the dentist, in the given status, some days in the past.</summary>
    private async Task<int> AddAppointmentAsync(string patientEmail, int dentistId,
        AppointmentStatus status = AppointmentStatus.Completed)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();

        var patientId = await db.Patients
            .Where(p => p.User.Email == patientEmail)
            .Select(p => p.Id)
            .SingleAsync();
        var serviceId = await db.DentalServices.Select(x => x.Id).FirstAsync();

        // A different start for every appointment (unique (DentistId, StartUtc) on SQL Server)
        var startUtc = DateTime.UtcNow.Date.AddDays(-Random.Shared.Next(2, 300)).AddMinutes(Random.Shared.Next(0, 600));
        var appointment = new AppointmentEntity
        {
            PatientId = patientId,
            DentistId = dentistId,
            StartUtc = startUtc,
            EndUtc = startUtc.AddMinutes(30),
            Status = status,
            CompletedAtUtc = status == AppointmentStatus.Completed ? startUtc.AddMinutes(30) : null,
            CancelledAtUtc = status == AppointmentStatus.Cancelled ? startUtc.AddDays(-2) : null,
            Services = new List<AppointmentServiceEntity>
            {
                new() { DentalServiceId = serviceId, PriceAtTimeBam = 50m }
            }
        };
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync();

        return appointment.Id;
    }

    private static Task<HttpResponseMessage> RateAsync(HttpClient client, int appointmentId, int score, string? comment = null) =>
        client.PutAsJsonAsync(RatingUrl(appointmentId), new { Score = score, Comment = comment });

    /// <summary>Rates the appointment and checks that it worked (201 for the first rating, 204 for a change).</summary>
    private static async Task RateOkAsync(HttpClient client, int appointmentId, int score, string? comment = null)
    {
        var response = await RateAsync(client, appointmentId, score, comment);
        Assert.True(response.StatusCode is HttpStatusCode.Created or HttpStatusCode.NoContent,
            $"Expected 201 or 204, got {(int)response.StatusCode}.");
    }

    /// <summary>The dentist as shown in the public list (found by his unique last name).</summary>
    private async Task<ListPublicDentistsQueryDto> GetPublicDentistAsync(string lastname)
    {
        var page = await _factory.CreateClient()
            .GetFromJsonAsync<PageResult<ListPublicDentistsQueryDto>>($"api/public/dentists?search={lastname}");
        return Assert.Single(page!.Items);
    }

    // ===== PUT: create and change =====

    [Fact]
    public async Task Put_FirstRating_Returns201_AndCreatesRow()
    {
        // Arrange
        var (dentistId, _, _) = await CreateDentistAsync();
        var (email, patient) = await RegisterPatientAsync();
        var id = await AddAppointmentAsync(email, dentistId);

        // Act
        var response = await RateAsync(patient, id, 5, "  Odlično!  ");

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<CreatedResponse>();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
        var rating = await db.DentistRatings.SingleAsync(x => x.AppointmentId == id);
        Assert.Equal(created!.Id, rating.Id);
        Assert.Equal(5, rating.Score);
        Assert.Equal("Odlično!", rating.Comment);
    }

    [Fact]
    public async Task Put_SecondRating_Returns204_AndChangesSameRow()
    {
        // Arrange
        var (dentistId, _, _) = await CreateDentistAsync();
        var (email, patient) = await RegisterPatientAsync();
        var id = await AddAppointmentAsync(email, dentistId);
        Assert.Equal(HttpStatusCode.Created, (await RateAsync(patient, id, 2, "Loše")).StatusCode);

        // Act
        var response = await RateAsync(patient, id, 4, "Ipak dobro");

        // Assert: still one row, with the new values
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
        var rating = await db.DentistRatings.SingleAsync(x => x.AppointmentId == id);
        Assert.Equal(4, rating.Score);
        Assert.Equal("Ipak dobro", rating.Comment);
    }

    [Fact]
    public async Task Put_CommentOnlySpaces_IsSavedAsNull()
    {
        var (dentistId, _, _) = await CreateDentistAsync();
        var (email, patient) = await RegisterPatientAsync();
        var id = await AddAppointmentAsync(email, dentistId);

        await RateOkAsync(patient, id, 3, "    ");

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
        var rating = await db.DentistRatings.SingleAsync(x => x.AppointmentId == id);
        Assert.Null(rating.Comment);
    }

    // ===== PUT: rules =====

    [Theory]
    [InlineData(AppointmentStatus.Scheduled)]
    [InlineData(AppointmentStatus.Cancelled)]
    public async Task Put_AppointmentNotCompleted_Returns409(AppointmentStatus status)
    {
        var (dentistId, _, _) = await CreateDentistAsync();
        var (email, patient) = await RegisterPatientAsync();
        var id = await AddAppointmentAsync(email, dentistId, status);

        var response = await RateAsync(patient, id, 5);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Put_SomebodyElsesAppointment_Returns404()
    {
        var (dentistId, _, _) = await CreateDentistAsync();
        var (ownerEmail, _) = await RegisterPatientAsync();
        var (_, otherPatient) = await RegisterPatientAsync();
        var id = await AddAppointmentAsync(ownerEmail, dentistId);

        var response = await RateAsync(otherPatient, id, 5);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Put_MissingAppointment_Returns404()
    {
        var (_, patient) = await RegisterPatientAsync();

        var response = await RateAsync(patient, int.MaxValue, 5);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Put_AsDentistOrAdmin_Returns403()
    {
        var (dentistId, _, dentist) = await CreateDentistAsync();
        var (email, _) = await RegisterPatientAsync();
        var id = await AddAppointmentAsync(email, dentistId);
        var admin = await _factory.GetAuthenticatedClientAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await RateAsync(dentist, id, 5)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await RateAsync(admin, id, 5)).StatusCode);
    }

    [Fact]
    public async Task Put_NotLoggedIn_Returns401()
    {
        var response = await RateAsync(_factory.CreateClient(), 1, 5);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public async Task Put_ScoreOutOfRange_Returns400(int score)
    {
        var (dentistId, _, _) = await CreateDentistAsync();
        var (email, patient) = await RegisterPatientAsync();
        var id = await AddAppointmentAsync(email, dentistId);

        var response = await RateAsync(patient, id, score);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Put_CommentTooLong_Returns400_AndCommentAtLimitIsOk()
    {
        var (dentistId, _, _) = await CreateDentistAsync();
        var (email, patient) = await RegisterPatientAsync();
        var id = await AddAppointmentAsync(email, dentistId);
        var max = DentistRatingEntity.Constraints.CommentMaxLength;

        var tooLong = await RateAsync(patient, id, 5, new string('a', max + 1));
        var atLimit = await RateAsync(patient, id, 5, new string('a', max));

        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Equal(HttpStatusCode.Created, atLimit.StatusCode);
    }

    // ===== GET rating of an appointment =====

    [Fact]
    public async Task Get_PatientDentistAndAdmin_SeeTheRating()
    {
        var (dentistId, _, dentist) = await CreateDentistAsync();
        var (email, patient) = await RegisterPatientAsync();
        var id = await AddAppointmentAsync(email, dentistId);
        await RateOkAsync(patient, id, 4, "Dobro");
        var admin = await _factory.GetAuthenticatedClientAsync();

        foreach (var client in new[] { patient, dentist, admin })
        {
            var rating = await client.GetFromJsonAsync<GetDentistRatingByAppointmentQueryDto>(RatingUrl(id));
            Assert.Equal(id, rating!.AppointmentId);
            Assert.Equal(4, rating.Score);
            Assert.Equal("Dobro", rating.Comment);
        }
    }

    [Fact]
    public async Task Get_SomebodyElsesAppointment_Returns404()
    {
        var (dentistId, _, _) = await CreateDentistAsync();
        var (_, _, otherDentist) = await CreateDentistAsync();
        var (email, patient) = await RegisterPatientAsync();
        var (_, otherPatient) = await RegisterPatientAsync();
        var id = await AddAppointmentAsync(email, dentistId);
        await RateOkAsync(patient, id, 5);

        Assert.Equal(HttpStatusCode.NotFound, (await otherPatient.GetAsync(RatingUrl(id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherDentist.GetAsync(RatingUrl(id))).StatusCode);
    }

    [Fact]
    public async Task Get_NoRatingYet_Returns404()
    {
        var (dentistId, _, _) = await CreateDentistAsync();
        var (email, patient) = await RegisterPatientAsync();
        var id = await AddAppointmentAsync(email, dentistId);

        var response = await patient.GetAsync(RatingUrl(id));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ===== average in the public dentist list =====

    [Fact]
    public async Task PublicList_NoRatings_AverageIsNull()
    {
        var (_, lastname, _) = await CreateDentistAsync();

        var dentist = await GetPublicDentistAsync(lastname);

        Assert.Null(dentist.AverageRating);
        Assert.Equal(0, dentist.RatingCount);
    }

    [Fact]
    public async Task PublicList_AverageIsCorrectAndRounded()
    {
        // Arrange: 5 + 4 + 4 + 4 = 17, 17 / 4 = 4.25 -> 4.3
        var (dentistId, lastname, _) = await CreateDentistAsync();
        var (email, patient) = await RegisterPatientAsync();
        foreach (var score in new[] { 5, 4, 4, 4 })
            await RateOkAsync(patient, await AddAppointmentAsync(email, dentistId), score);

        // Act
        var dentist = await GetPublicDentistAsync(lastname);

        // Assert
        Assert.Equal(4.3m, dentist.AverageRating);
        Assert.Equal(4, dentist.RatingCount);
    }

    [Fact]
    public async Task PublicList_ChangedRating_IsCountedOnce()
    {
        var (dentistId, lastname, _) = await CreateDentistAsync();
        var (email, patient) = await RegisterPatientAsync();
        var id = await AddAppointmentAsync(email, dentistId);
        await RateOkAsync(patient, id, 1);
        await RateOkAsync(patient, id, 5);

        var dentist = await GetPublicDentistAsync(lastname);

        Assert.Equal(5.0m, dentist.AverageRating);
        Assert.Equal(1, dentist.RatingCount);
    }

    // ===== public list of reviews =====

    [Fact]
    public async Task PublicRatings_ShowShortName_NeverFullLastNameOrEmail()
    {
        // Arrange
        var (dentistId, _, _) = await CreateDentistAsync();
        var (email, patient) = await RegisterPatientAsync("Amar", "Begić");
        await RateOkAsync(patient, await AddAppointmentAsync(email, dentistId), 5, "Super");

        // Act
        var response = await _factory.CreateClient().GetAsync(PublicRatingsUrl(dentistId));
        var json = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Amar B.", json);
        Assert.DoesNotContain("Begić", json);
        Assert.DoesNotContain("Begi\\u0107", json);
        Assert.DoesNotContain(email, json);
    }

    [Fact]
    public async Task PublicRatings_NewestFirst_WithPaging()
    {
        var (dentistId, _, _) = await CreateDentistAsync();
        var (email, patient) = await RegisterPatientAsync();
        foreach (var score in new[] { 1, 2, 3 })
            await RateOkAsync(patient, await AddAppointmentAsync(email, dentistId), score);

        var page = await _factory.CreateClient().GetFromJsonAsync<PageResult<ListPublicDentistRatingsQueryDto>>(
            $"{PublicRatingsUrl(dentistId)}?paging.page=1&paging.pageSize=2");

        Assert.Equal(3, page!.TotalItems);
        Assert.Equal(2, page.Items.Count);
        // the last one rated (3) comes first
        Assert.Equal(3, page.Items[0].Score);
        Assert.Equal(2, page.Items[1].Score);
    }

    [Fact]
    public async Task PublicRatings_MissingDentist_Returns404()
    {
        var response = await _factory.CreateClient().GetAsync(PublicRatingsUrl(int.MaxValue));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ===== dentist: my ratings =====

    [Fact]
    public async Task MyRatings_DentistSeesOnlyOwnRatings_WithAverage()
    {
        // Arrange: two dentists, the same patient rates both
        var (dentistAId, _, dentistA) = await CreateDentistAsync();
        var (dentistBId, _, _) = await CreateDentistAsync();
        var (email, patient) = await RegisterPatientAsync("Lejla", "Hodžić");
        var ownId1 = await AddAppointmentAsync(email, dentistAId);
        var ownId2 = await AddAppointmentAsync(email, dentistAId);
        var otherId = await AddAppointmentAsync(email, dentistBId);
        await RateOkAsync(patient, ownId1, 5);
        await RateOkAsync(patient, ownId2, 4);
        await RateOkAsync(patient, otherId, 1);

        // Act
        var result = await dentistA.GetFromJsonAsync<ListMyDentistRatingsQueryDto>(MyRatingsUrl);

        // Assert
        Assert.Equal(2, result!.RatingCount);
        Assert.Equal(4.5m, result.AverageRating);
        Assert.Equal(2, result.Ratings.TotalItems);
        Assert.All(result.Ratings.Items, x => Assert.Contains(x.AppointmentId, new[] { ownId1, ownId2 }));
        Assert.All(result.Ratings.Items, x => Assert.Equal("Hodžić", x.PatientLastname));
    }

    [Fact]
    public async Task MyRatings_NoRatings_AverageIsNull()
    {
        var (_, _, dentist) = await CreateDentistAsync();

        var result = await dentist.GetFromJsonAsync<ListMyDentistRatingsQueryDto>(MyRatingsUrl);

        Assert.Null(result!.AverageRating);
        Assert.Equal(0, result.RatingCount);
        Assert.Empty(result.Ratings.Items);
    }

    [Fact]
    public async Task MyRatings_AsPatientOrAdmin_Returns403()
    {
        var (_, patient) = await RegisterPatientAsync();
        var admin = await _factory.GetAuthenticatedClientAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await patient.GetAsync(MyRatingsUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(MyRatingsUrl)).StatusCode);
    }
}
