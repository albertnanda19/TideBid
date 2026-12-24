using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text;
using Shouldly;
using TideBid.Landing.Domain.Landings;
using TideBid.Landing.Domain.Lots;

namespace TideBid.IntegrationTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-02")]
public sealed class LotEndpointTests
{
    [Fact]
    public async Task PostLot_WithValidBodyByOfficer_Returns201WithLocationETagNormalizedBodyAndSealsLanding()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = await CreateLandingAsync(client);

        using var response = await LandingTestRequests.SendPostLotAsync(client, landingId, LandingTestRequests.LotBodyJson(speciesCode: " skj ", grade: " a "), LandingTestRequests.OfficerAuth, NewKey());

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        LandingTestRequests.RequiredHeader(response, "ETag").ShouldBe("\"2\"");
        var root = await LandingTestRequests.ReadJsonAsync(response);
        string lotId = root.GetProperty("lotId").GetString()!;
        LandingTestRequests.RequiredHeader(response, "Location").ShouldBe($"/api/v1/lots/{lotId}");
        root.GetProperty("landingId").GetString().ShouldBe(landingId);
        root.GetProperty("speciesCode").GetString().ShouldBe("SKJ");
        root.GetProperty("speciesEnglishName").GetString().ShouldBe("Skipjack Tuna");
        root.GetProperty("speciesScientificName").GetString().ShouldBe("Katsuwonus pelamis");
        root.GetProperty("grade").GetString().ShouldBe("A");
        root.GetProperty("weightKg").GetDecimal().ShouldBe(25.5m);
        root.GetProperty("reservePricePerKgRupiah").GetInt64().ShouldBe(15000);
        root.GetProperty("version").GetInt64().ShouldBe(2);
        root.GetProperty("createdAtUtc").GetDateTimeOffset().ShouldBe(LandingTestApiFactory.InitialNow);

        var lot = await factory.LotRepository.LoadAsync(LotId.FromGuid(Guid.Parse(lotId)), TestContext.Current.CancellationToken);
        lot.ShouldNotBeNull();
        lot.CreatedBy.ShouldBe("officer-1");
        lot.GradedBy.ShouldBe("officer-1");
        var landing = await factory.LandingRepository.LoadAsync(LandingId.FromGuid(Guid.Parse(landingId)), TestContext.Current.CancellationToken);
        landing.ShouldNotBeNull();
        landing.IsSealed.ShouldBeTrue();
        landing.Version.ShouldBe(2);
    }

    [Fact]
    public async Task PostLot_SecondLotForSealedLanding_Returns201WithoutAnotherSeal()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = await CreateLandingAsync(client);
        using var first = await LandingTestRequests.SendPostLotAsync(client, landingId, LandingTestRequests.LotBodyJson(), LandingTestRequests.OfficerAuth, NewKey());
        first.StatusCode.ShouldBe(HttpStatusCode.Created);

        using var second = await LandingTestRequests.SendPostLotAsync(client, landingId, LandingTestRequests.LotBodyJson(grade: "B"), LandingTestRequests.OfficerAuth, NewKey());

        second.StatusCode.ShouldBe(HttpStatusCode.Created);
        var landing = await factory.LandingRepository.LoadAsync(LandingId.FromGuid(Guid.Parse(landingId)), TestContext.Current.CancellationToken);
        landing.ShouldNotBeNull();
        landing.Version.ShouldBe(2);
        factory.LotRepository.LotCount.ShouldBe(2);
    }

    [Fact]
    public async Task PostLot_WithNullBody_Returns400WithAllRequiredCodes()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = await CreateLandingAsync(client);

        using var response = await LandingTestRequests.SendPostLotAsync(client, landingId, "null", LandingTestRequests.OfficerAuth, NewKey());

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var root = await LandingTestRequests.ReadJsonAsync(response);
        LandingTestRequests.AssertProblem(root, 400, "Lot.SpeciesRequired");
        var errors = root.GetProperty("errors");
        errors.TryGetProperty("Lot.GradeRequired", out _).ShouldBeTrue();
        errors.TryGetProperty("Lot.WeightNotPositive", out _).ShouldBeTrue();
        errors.TryGetProperty("Lot.ReservePriceNotPositive", out _).ShouldBeTrue();
    }

    [Theory]
    [InlineData("speciesCode", null, "Lot.SpeciesRequired")]
    [InlineData("speciesCode", "XXX", "Lot.SpeciesUnsupported")]
    [InlineData("grade", null, "Lot.GradeRequired")]
    [InlineData("grade", "D", "Lot.GradeUnsupported")]
    public async Task PostLot_WithInvalidSpeciesOrGrade_Returns400WithStableCode(string field, string? value, string expectedCode)
    {
        string body = field == "speciesCode"
            ? LandingTestRequests.LotBodyJson(speciesCode: value)
            : LandingTestRequests.LotBodyJson(grade: value);
        await AssertPostLotValidationAsync(body, expectedCode);
    }

    [Theory]
    [InlineData("0", "Lot.WeightNotPositive")]
    [InlineData("10000.01", "Lot.WeightTooLarge")]
    [InlineData("1.234", "Lot.WeightInvalidScale")]
    public async Task PostLot_WithInvalidWeight_Returns400WithStableCode(string weight, string expectedCode)
    {
        await AssertPostLotValidationAsync(LandingTestRequests.LotBodyJson(weightKg: decimal.Parse(weight, System.Globalization.CultureInfo.InvariantCulture)), expectedCode);
    }

    [Theory]
    [InlineData(0, "Lot.ReservePriceNotPositive")]
    [InlineData(10000001, "Lot.ReservePriceTooLarge")]
    public async Task PostLot_WithInvalidReservePrice_Returns400WithStableCode(long price, string expectedCode)
    {
        await AssertPostLotValidationAsync(LandingTestRequests.LotBodyJson(reservePricePerKg: price), expectedCode);
    }

    [Fact]
    public async Task PostLot_WithMultipleInvalidFields_ReturnsAllCodesTogether()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = await CreateLandingAsync(client);
        string body = LandingTestRequests.LotBodyJson(speciesCode: "XXX", grade: "D", weightKg: 0, reservePricePerKg: 0);

        using var response = await LandingTestRequests.SendPostLotAsync(client, landingId, body, LandingTestRequests.OfficerAuth, NewKey());

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var root = await LandingTestRequests.ReadJsonAsync(response);
        LandingTestRequests.AssertProblem(root, 400, "Lot.SpeciesUnsupported");
        var errors = root.GetProperty("errors");
        errors.TryGetProperty("Lot.GradeUnsupported", out _).ShouldBeTrue();
        errors.TryGetProperty("Lot.WeightNotPositive", out _).ShouldBeTrue();
        errors.TryGetProperty("Lot.ReservePriceNotPositive", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task PostLot_WithNonGuidLandingId_Returns400LandingIdInvalid()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendPostLotAsync(client, "not-a-guid", LandingTestRequests.LotBodyJson(), LandingTestRequests.OfficerAuth, NewKey());

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 400, "Lot.LandingIdInvalid");
    }

    [Fact]
    public async Task PostLot_WithEmptyGuidLandingId_Returns400LandingIdRequired()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendPostLotAsync(client, Guid.Empty.ToString(), LandingTestRequests.LotBodyJson(), LandingTestRequests.OfficerAuth, NewKey());

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 400, "Lot.LandingIdRequired");
    }

    [Fact]
    public async Task PostLot_WhenLandingMissing_Returns404LandingNotFound()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendPostLotAsync(client, Guid.NewGuid().ToString(), LandingTestRequests.LotBodyJson(), LandingTestRequests.OfficerAuth, NewKey());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 404, "Lot.LandingNotFound");
        factory.LotRepository.LotCount.ShouldBe(0);
    }

    [Fact]
    public async Task PostLot_WithoutIdempotencyKey_Returns400KeyMissing()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = await CreateLandingAsync(client);

        using var response = await LandingTestRequests.SendPostLotAsync(client, landingId, LandingTestRequests.LotBodyJson(), LandingTestRequests.OfficerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 400, "Idempotency.KeyMissing");
    }

    [Fact]
    public async Task PostLot_WithSameKeyAndBodyTwice_ReplaysStoredResponseAndExecutesOnce()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = await CreateLandingAsync(client);
        string body = LandingTestRequests.LotBodyJson();
        string key = NewKey();

        using var first = await LandingTestRequests.SendPostLotAsync(client, landingId, body, LandingTestRequests.OfficerAuth, key);
        string firstBody = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var second = await LandingTestRequests.SendPostLotAsync(client, landingId, body, LandingTestRequests.OfficerAuth, key);
        string secondBody = await second.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.StatusCode.ShouldBe(HttpStatusCode.Created);
        secondBody.ShouldBe(firstBody);
        LandingTestRequests.RequiredHeader(second, "Idempotency-Replayed").ShouldBe("true");
        LandingTestRequests.RequiredHeader(second, "ETag").ShouldBe("\"2\"");
        factory.LotRepository.LotCount.ShouldBe(1);
    }

    [Fact]
    public async Task PostLot_WithSameKeyAndDifferentBody_Returns422KeyReuseMismatch()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = await CreateLandingAsync(client);
        string key = NewKey();
        using var first = await LandingTestRequests.SendPostLotAsync(client, landingId, LandingTestRequests.LotBodyJson(), LandingTestRequests.OfficerAuth, key);

        using var second = await LandingTestRequests.SendPostLotAsync(client, landingId, LandingTestRequests.LotBodyJson(grade: "B"), LandingTestRequests.OfficerAuth, key);

        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(second), 422, "Idempotency.KeyReuseMismatch");
    }

    [Fact]
    public async Task PostLot_WhenVersionConflictOccurs_Replays409ForSameKeyAndRequiresNewKeyToRetry()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = await CreateLandingAsync(client);
        var typedLandingId = LandingId.FromGuid(Guid.Parse(landingId));
        factory.LotRepository.BeforeAppendAsync = async () =>
        {
            factory.LotRepository.BeforeAppendAsync = null;
            var append = await factory.LandingRepository.AppendAsync(typedLandingId, 1, [new LandingSealed(typedLandingId, LandingTestApiFactory.InitialNow, "officer-1")], TestContext.Current.CancellationToken).ConfigureAwait(false);
            append.IsSuccess.ShouldBeTrue();
        };
        string body = LandingTestRequests.LotBodyJson();
        string key = NewKey();

        using var conflict = await LandingTestRequests.SendPostLotAsync(client, landingId, body, LandingTestRequests.OfficerAuth, key);

        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(conflict), 409, "Lot.VersionConflict");
        factory.LotRepository.LotCount.ShouldBe(0);

        using var replay = await LandingTestRequests.SendPostLotAsync(client, landingId, body, LandingTestRequests.OfficerAuth, key);

        replay.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        LandingTestRequests.RequiredHeader(replay, "Idempotency-Replayed").ShouldBe("true");
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(replay), 409, "Lot.VersionConflict");
        factory.LotRepository.LotCount.ShouldBe(0);

        using var retry = await LandingTestRequests.SendPostLotAsync(client, landingId, body, LandingTestRequests.OfficerAuth, NewKey());

        retry.StatusCode.ShouldBe(HttpStatusCode.Created);
        factory.LotRepository.LotCount.ShouldBe(1);
    }

    [Fact]
    public async Task PostLot_WithTextPlainContent_Returns415()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = await CreateLandingAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/landings/{landingId}/lots")
        {
            Content = new StringContent("{}", Encoding.UTF8, "text/plain")
        };
        request.Headers.TryAddWithoutValidation(LandingTestAuthenticationHandler.HeaderName, LandingTestRequests.OfficerAuth);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", NewKey());

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
    }

    [Fact]
    public async Task GetLot_WhenLotExists_Returns200WithETag()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string lotId = await CreateLotAsync(client);

        using var response = await LandingTestRequests.SendGetLotAsync(client, lotId, LandingTestRequests.OfficerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        LandingTestRequests.RequiredHeader(response, "ETag").ShouldBe("\"2\"");
        var root = await LandingTestRequests.ReadJsonAsync(response);
        root.GetProperty("lotId").GetString().ShouldBe(lotId);
        root.GetProperty("version").GetInt64().ShouldBe(2);
    }

    [Fact]
    public async Task GetLot_WhenLotMissing_Returns404NotFound()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendGetLotAsync(client, Guid.NewGuid().ToString(), LandingTestRequests.OfficerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 404, "Lot.NotFound");
    }

    [Fact]
    public async Task GetLot_WithNonGuidId_Returns400IdInvalid()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendGetLotAsync(client, "not-a-guid", LandingTestRequests.OfficerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 400, "Lot.IdInvalid");
    }

    [Fact]
    public async Task GetLot_WithEmptyGuidId_Returns400IdRequired()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendGetLotAsync(client, Guid.Empty.ToString(), LandingTestRequests.OfficerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 400, "Lot.IdRequired");
    }

    private static string NewKey() => Guid.NewGuid().ToString();

    private static async Task AssertPostLotValidationAsync(string body, string expectedCode)
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = await CreateLandingAsync(client).ConfigureAwait(false);

        using var response = await LandingTestRequests.SendPostLotAsync(client, landingId, body, LandingTestRequests.OfficerAuth, NewKey()).ConfigureAwait(false);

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

    private static async Task<string> CreateLotAsync(HttpClient client)
    {
        string landingId = await CreateLandingAsync(client).ConfigureAwait(false);
        using var response = await LandingTestRequests.SendPostLotAsync(client, landingId, LandingTestRequests.LotBodyJson(), LandingTestRequests.OfficerAuth, NewKey()).ConfigureAwait(false);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var root = await LandingTestRequests.ReadJsonAsync(response).ConfigureAwait(false);
        return root.GetProperty("lotId").GetString()!;
    }
}
