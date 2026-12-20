using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text;
using System.Text.Json;
using Shouldly;

namespace TideBid.IntegrationTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-01")]
public sealed class LandingEndpointTests
{
    [Fact]
    public async Task PostLanding_WithValidBodyByOfficer_Returns201WithLocationETagAndNormalizedBody()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        const string body = """{"vesselName":"  KM Sinar  ","vesselRegistrationNumber":" REG-001 ","skipperName":" Budi ","catchZoneCode":"571","landedAt":"2026-01-02T10:00:00+07:00","recordedBy":"attacker","landingId":"00000000-0000-0000-0000-000000000000","version":99}""";

        using var response = await LandingTestRequests.SendPostAsync(client, body, LandingTestRequests.OfficerAuth, NewKey());

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        LandingTestRequests.RequiredHeader(response, "ETag").ShouldBe("\"1\"");
        var root = await LandingTestRequests.ReadJsonAsync(response);
        string landingId = root.GetProperty("landingId").GetString()!;
        LandingTestRequests.RequiredHeader(response, "Location").ShouldBe($"/api/v1/landings/{landingId}");
        root.GetProperty("vesselName").GetString().ShouldBe("KM Sinar");
        root.GetProperty("vesselRegistrationNumber").GetString().ShouldBe("REG-001");
        root.GetProperty("skipperName").GetString().ShouldBe("Budi");
        root.GetProperty("catchZoneCode").GetString().ShouldBe("571");
        root.GetProperty("landedAtUtc").GetDateTimeOffset().ShouldBe(new DateTimeOffset(2026, 1, 2, 3, 0, 0, TimeSpan.Zero));
        root.GetProperty("recordedAtUtc").GetDateTimeOffset().ShouldBe(LandingTestApiFactory.InitialNow);
        root.GetProperty("recordedBy").GetString().ShouldBe("officer-1");
        root.GetProperty("isSealed").GetBoolean().ShouldBeFalse();
        root.GetProperty("version").GetInt64().ShouldBe(1);
    }

    [Fact]
    public async Task PostLanding_WithoutIdempotencyKey_Returns400KeyMissing()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendPostAsync(client, LandingTestRequests.BodyJson(), LandingTestRequests.OfficerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 400, "Idempotency.KeyMissing");
    }

    [Fact]
    public async Task PostLanding_WithSameKeyAndBodyTwice_ReplaysStoredResponseAndExecutesOnce()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string body = LandingTestRequests.BodyJson();
        string key = NewKey();

        using var first = await LandingTestRequests.SendPostAsync(client, body, LandingTestRequests.OfficerAuth, key);
        string firstBody = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var second = await LandingTestRequests.SendPostAsync(client, body, LandingTestRequests.OfficerAuth, key);
        string secondBody = await second.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.StatusCode.ShouldBe(HttpStatusCode.Created);
        secondBody.ShouldBe(firstBody);
        LandingTestRequests.RequiredHeader(second, "Idempotency-Replayed").ShouldBe("true");
        LandingTestRequests.RequiredHeader(second, "ETag").ShouldBe("\"1\"");
        factory.LandingRepository.LandingCount.ShouldBe(1);
    }

    [Fact]
    public async Task PostLanding_WithSameKeyAndDifferentBody_Returns422KeyReuseMismatch()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string key = NewKey();
        using var first = await LandingTestRequests.SendPostAsync(client, LandingTestRequests.BodyJson(), LandingTestRequests.OfficerAuth, key);

        using var second = await LandingTestRequests.SendPostAsync(client, LandingTestRequests.BodyJson(vesselName: "KM Lain"), LandingTestRequests.OfficerAuth, key);

        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(second), 422, "Idempotency.KeyReuseMismatch");
    }

    [Fact]
    public async Task PostLanding_WithTextPlainContent_Returns415()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/landings")
        {
            Content = new StringContent("{}", Encoding.UTF8, "text/plain")
        };
        request.Headers.TryAddWithoutValidation(LandingTestAuthenticationHandler.HeaderName, LandingTestRequests.OfficerAuth);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", NewKey());

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
    }

    [Fact]
    public async Task PostLanding_WithNullBody_Returns400VesselNameRequired()
    {
        await AssertPostValidationAsync("null", "Landing.VesselNameRequired");
    }

    [Fact]
    public async Task PostLanding_WithEmptyVesselName_Returns400VesselNameRequired()
    {
        await AssertPostValidationAsync(LandingTestRequests.BodyJson(vesselName: " "), "Landing.VesselNameRequired");
    }

    [Fact]
    public async Task PostLanding_WithTooLongVesselName_Returns400VesselNameTooLong()
    {
        await AssertPostValidationAsync(LandingTestRequests.BodyJson(vesselName: new string('A', 101)), "Landing.VesselNameTooLong");
    }

    [Fact]
    public async Task PostLanding_WithEmptyRegistrationNumber_Returns400RegistrationRequired()
    {
        await AssertPostValidationAsync(LandingTestRequests.BodyJson(vesselRegistrationNumber: ""), "Landing.VesselRegistrationNumberRequired");
    }

    [Fact]
    public async Task PostLanding_WithTooLongRegistrationNumber_Returns400RegistrationTooLong()
    {
        await AssertPostValidationAsync(LandingTestRequests.BodyJson(vesselRegistrationNumber: new string('B', 51)), "Landing.VesselRegistrationNumberTooLong");
    }

    [Fact]
    public async Task PostLanding_WithEmptySkipperName_Returns400SkipperNameRequired()
    {
        await AssertPostValidationAsync(LandingTestRequests.BodyJson(skipperName: ""), "Landing.SkipperNameRequired");
    }

    [Fact]
    public async Task PostLanding_WithTooLongSkipperName_Returns400SkipperNameTooLong()
    {
        await AssertPostValidationAsync(LandingTestRequests.BodyJson(skipperName: new string('C', 101)), "Landing.SkipperNameTooLong");
    }

    [Fact]
    public async Task PostLanding_WithUnsupportedCatchZone_Returns400CatchZoneUnsupported()
    {
        await AssertPostValidationAsync(LandingTestRequests.BodyJson(catchZoneCode: "999"), "Landing.CatchZoneUnsupported");
    }

    [Fact]
    public async Task PostLanding_WithEmptyLandedAt_Returns400LandedAtRequired()
    {
        await AssertPostValidationAsync(LandingTestRequests.BodyJson(landedAt: ""), "Landing.LandedAtRequired");
    }

    [Fact]
    public async Task PostLanding_WithMalformedLandedAt_Returns400LandedAtInvalidFormat()
    {
        await AssertPostValidationAsync(LandingTestRequests.BodyJson(landedAt: "not-a-date"), "Landing.LandedAtInvalidFormat");
    }

    [Fact]
    public async Task PostLanding_WithOffsetLessLandedAt_Returns400LandedAtMissingOffset()
    {
        await AssertPostValidationAsync(LandingTestRequests.BodyJson(landedAt: "2026-01-02T03:00:00"), "Landing.LandedAtMissingOffset");
    }

    [Fact]
    public async Task PostLanding_WithFutureLandedAt_Returns400LandedAtInFuture()
    {
        await AssertPostValidationAsync(LandingTestRequests.BodyJson(landedAt: "2026-01-03T00:00:00Z"), "Landing.LandedAtInFuture");
    }

    [Fact]
    public async Task PostLanding_WithMultipleInvalidFields_ReturnsAllCodesTogether()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string body = LandingTestRequests.BodyJson(vesselName: "", catchZoneCode: "999", landedAt: "2026-01-03T00:00:00Z");

        using var response = await LandingTestRequests.SendPostAsync(client, body, LandingTestRequests.OfficerAuth, NewKey());

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var root = await LandingTestRequests.ReadJsonAsync(response);
        LandingTestRequests.AssertProblem(root, 400, "Landing.VesselNameRequired");
        var errors = root.GetProperty("errors");
        errors.TryGetProperty("Landing.VesselNameRequired", out _).ShouldBeTrue();
        errors.TryGetProperty("Landing.CatchZoneUnsupported", out _).ShouldBeTrue();
        errors.TryGetProperty("Landing.LandedAtInFuture", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task GetLanding_WhenLandingExists_Returns200WithETag()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = await CreateLandingAsync(client);

        using var response = await LandingTestRequests.SendGetAsync(client, landingId, LandingTestRequests.OfficerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        LandingTestRequests.RequiredHeader(response, "ETag").ShouldBe("\"1\"");
        var root = await LandingTestRequests.ReadJsonAsync(response);
        root.GetProperty("landingId").GetString().ShouldBe(landingId);
        root.GetProperty("version").GetInt64().ShouldBe(1);
    }

    [Fact]
    public async Task GetLanding_WhenLandingMissing_Returns404NotFound()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendGetAsync(client, Guid.NewGuid().ToString(), LandingTestRequests.OfficerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 404, "Landing.NotFound");
    }

    [Fact]
    public async Task GetLanding_WithNonGuidId_Returns400IdInvalid()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendGetAsync(client, "not-a-guid", LandingTestRequests.OfficerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 400, "Landing.IdInvalid");
    }

    [Fact]
    public async Task PutLanding_WithChangedValuesAndMatchingETag_Returns200WithNewETag()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = await CreateLandingAsync(client);

        using var response = await LandingTestRequests.SendPutAsync(client, landingId, LandingTestRequests.BodyJson(vesselName: "KM Baru"), LandingTestRequests.OfficerAuth, "\"1\"");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        LandingTestRequests.RequiredHeader(response, "ETag").ShouldBe("\"2\"");
        var root = await LandingTestRequests.ReadJsonAsync(response);
        root.GetProperty("vesselName").GetString().ShouldBe("KM Baru");
        root.GetProperty("version").GetInt64().ShouldBe(2);
    }

    [Fact]
    public async Task PutLanding_WithIdenticalValues_Returns200WithUnchangedETag()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = await CreateLandingAsync(client);

        using var response = await LandingTestRequests.SendPutAsync(client, landingId, LandingTestRequests.BodyJson(), LandingTestRequests.OfficerAuth, "\"1\"");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        LandingTestRequests.RequiredHeader(response, "ETag").ShouldBe("\"1\"");
        var root = await LandingTestRequests.ReadJsonAsync(response);
        root.GetProperty("version").GetInt64().ShouldBe(1);
    }

    [Fact]
    public async Task PutLanding_WithoutIfMatch_Returns428IfMatchRequired()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = await CreateLandingAsync(client);

        using var response = await LandingTestRequests.SendPutAsync(client, landingId, LandingTestRequests.BodyJson(vesselName: "KM Baru"), LandingTestRequests.OfficerAuth);

        ((int)response.StatusCode).ShouldBe(428);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 428, "Landing.IfMatchRequired");
    }

    [Theory]
    [InlineData("*")]
    [InlineData("W/\"1\"")]
    [InlineData("abc")]
    [InlineData("1")]
    [InlineData("\"-1\"")]
    [InlineData("\"x\"")]
    public async Task PutLanding_WithMalformedIfMatch_Returns400IfMatchInvalid(string ifMatch)
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = await CreateLandingAsync(client);

        using var response = await LandingTestRequests.SendPutAsync(client, landingId, LandingTestRequests.BodyJson(vesselName: "KM Baru"), LandingTestRequests.OfficerAuth, ifMatch);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 400, "Landing.IfMatchInvalid");
    }

    [Fact]
    public async Task PutLanding_WithStaleVersion_Returns409VersionConflict()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = await CreateLandingAsync(client);

        using var response = await LandingTestRequests.SendPutAsync(client, landingId, LandingTestRequests.BodyJson(vesselName: "KM Baru"), LandingTestRequests.OfficerAuth, "\"99\"");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 409, "Landing.VersionConflict");
    }

    [Fact]
    public async Task PutLanding_WhenLandingSealed_Returns409Sealed()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = factory.LandingRepository.SeedSealedLanding().Value.ToString();

        using var response = await LandingTestRequests.SendPutAsync(client, landingId, LandingTestRequests.BodyJson(), LandingTestRequests.OfficerAuth, "\"2\"");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 409, "Landing.Sealed");
    }

    [Fact]
    public async Task PutLanding_WhenLandingMissing_Returns404NotFound()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendPutAsync(client, Guid.NewGuid().ToString(), LandingTestRequests.BodyJson(), LandingTestRequests.OfficerAuth, "\"1\"");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 404, "Landing.NotFound");
    }

    [Fact]
    public async Task PutLanding_WithNonGuidId_Returns400IdInvalid()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendPutAsync(client, "not-a-guid", LandingTestRequests.BodyJson(), LandingTestRequests.OfficerAuth, "\"1\"");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 400, "Landing.IdInvalid");
    }

    private static string NewKey() => Guid.NewGuid().ToString();

    private static async Task AssertPostValidationAsync(string body, string expectedCode)
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendPostAsync(client, body, LandingTestRequests.OfficerAuth, NewKey()).ConfigureAwait(false);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response).ConfigureAwait(false), 400, expectedCode);
    }

    private static async Task<string> CreateLandingAsync(HttpClient client)
    {
        using var response = await LandingTestRequests.SendPostAsync(client, LandingTestRequests.BodyJson(), LandingTestRequests.OfficerAuth, NewKey()).ConfigureAwait(false);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var root = await LandingTestRequests.ReadJsonAsync(response).ConfigureAwait(false);
        return root.GetProperty("landingId").GetString()!;
    }
}
