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
[Trait("Requirement", "NFR-09")]
public sealed class LotLabelEndpointTests
{
    [Fact]
    public async Task GetLotLabel_WhenLotExistsByOfficer_ReturnsPdfAttachment()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string lotId = await CreateLotAsync(client);

        using var response = await LandingTestRequests.SendGetLotLabelAsync(client, lotId, LandingTestRequests.OfficerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/pdf");
        var disposition = response.Content.Headers.ContentDisposition;
        disposition.ShouldNotBeNull();
        disposition.DispositionType.ShouldBe("attachment");
        disposition.FileName.ShouldBe($"lot-{lotId}-label.pdf");
        byte[] body = await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
        Encoding.Latin1.GetString(body[..5]).ShouldBe("%PDF-");
    }

    [Fact]
    public async Task GetLotLabel_WhenAnonymous_Returns401()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendGetLotLabelAsync(client, Guid.NewGuid().ToString(), auth: null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 401, "Request.Unauthenticated");
    }

    [Theory]
    [InlineData("fisher")]
    [InlineData("buyer")]
    [InlineData("auctioneer")]
    public async Task GetLotLabel_WithNonReaderRole_Returns403(string role)
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string lotId = await CreateLotAsync(client);

        using var response = await LandingTestRequests.SendGetLotLabelAsync(client, lotId, LandingTestRequests.Auth(role, $"{role}-1"));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 403, "Request.Forbidden");
    }

    [Fact]
    public async Task GetLotLabel_WhenAdmin_Returns200()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string lotId = await CreateLotAsync(client);

        using var response = await LandingTestRequests.SendGetLotLabelAsync(client, lotId, LandingTestRequests.AdminAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/pdf");
    }

    [Fact]
    public async Task GetLotLabel_WithNonGuidId_Returns400IdInvalid()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendGetLotLabelAsync(client, "not-a-guid", LandingTestRequests.OfficerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 400, "Lot.IdInvalid");
    }

    [Fact]
    public async Task GetLotLabel_WithEmptyGuidId_Returns400IdRequired()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendGetLotLabelAsync(client, Guid.Empty.ToString(), LandingTestRequests.OfficerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 400, "Lot.IdRequired");
    }

    [Fact]
    public async Task GetLotLabel_WhenLotMissing_Returns404NotFound()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendGetLotLabelAsync(client, Guid.NewGuid().ToString(), LandingTestRequests.OfficerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 404, "Lot.NotFound");
    }

    [Fact]
    public async Task GetLotLabel_WhenLandingMissing_Returns404LandingNotFound()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        var lotId = LotId.FromGuid(Guid.NewGuid());
        var landingId = LandingId.FromGuid(Guid.NewGuid());
        var declaration = LotDeclaration.TryCreate("SKJ", "A", 10m, 1000L).Value;
        var lot = Lot.Register(lotId, landingId, declaration.Species, declaration.Weight, declaration.ReservePricePerKg, "officer-1", LandingTestApiFactory.InitialNow).Value;
        lot.AssignGrade(declaration.Grade, "officer-1", LandingTestApiFactory.InitialNow).IsSuccess.ShouldBeTrue();
        var append = await factory.LotRepository.AppendNewLotAsync(lot, null, 0, TestContext.Current.CancellationToken);
        append.IsSuccess.ShouldBeTrue();

        using var response = await LandingTestRequests.SendGetLotLabelAsync(client, lotId.Value.ToString(), LandingTestRequests.OfficerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 404, "Lot.LandingNotFound");
    }

    [Fact]
    public async Task GetLotLabel_WhenPublicWebBaseUrlInvalid_Returns500WithoutLeakingValue()
    {
        const string sentinel = "not-a-url-sentinel-secret";
        using var factory = new LandingTestApiFactory(sentinel);
        using var client = factory.CreateClient();
        string lotId = await CreateLotAsync(client);

        using var response = await LandingTestRequests.SendGetLotLabelAsync(client, lotId, LandingTestRequests.OfficerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.ShouldNotContain(sentinel);
        using var document = System.Text.Json.JsonDocument.Parse(body);
        LandingTestRequests.AssertProblem(document.RootElement.Clone(), 500, "Lot.LabelBaseUrlInvalid");
    }

    [Fact]
    public async Task GetLotLabel_WhenLotLabelTimeZoneInvalid_Returns500WithoutLeakingValue()
    {
        const string sentinel = "Not/AZone-sentinel-secret";
        using var factory = new LandingTestApiFactory(lotLabelTimeZone: sentinel);
        using var client = factory.CreateClient();
        string lotId = await CreateLotAsync(client);

        using var response = await LandingTestRequests.SendGetLotLabelAsync(client, lotId, LandingTestRequests.OfficerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.ShouldNotContain(sentinel);
        using var document = System.Text.Json.JsonDocument.Parse(body);
        LandingTestRequests.AssertProblem(document.RootElement.Clone(), 500, "Lot.LabelTimeZoneInvalid");
    }

    [Fact]
    public async Task GetLotLabel_WhenRateLimitExceeded_Returns429WithRetryAfter()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string missingLotId = Guid.NewGuid().ToString();
        string? limitedBody = null;
        string? retryAfter = null;
        for (int attempt = 0; attempt < 400 && limitedBody is null; attempt++)
        {
            using var response = await LandingTestRequests.SendGetLotLabelAsync(client, missingLotId, LandingTestRequests.OfficerAuth);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                retryAfter = LandingTestRequests.RequiredHeader(response, "Retry-After");
                limitedBody = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            }
        }

        limitedBody.ShouldNotBeNull();
        retryAfter.ShouldNotBeNullOrWhiteSpace();
        using var document = System.Text.Json.JsonDocument.Parse(limitedBody);
        LandingTestRequests.AssertProblem(document.RootElement.Clone(), 429, "RateLimit.Exceeded");
    }

    private static async Task<string> CreateLandingAsync(HttpClient client)
    {
        using var response = await LandingTestRequests.SendPostAsync(client, LandingTestRequests.BodyJson(), LandingTestRequests.OfficerAuth, Guid.NewGuid().ToString()).ConfigureAwait(false);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var root = await LandingTestRequests.ReadJsonAsync(response).ConfigureAwait(false);
        return root.GetProperty("landingId").GetString()!;
    }

    private static async Task<string> CreateLotAsync(HttpClient client)
    {
        string landingId = await CreateLandingAsync(client).ConfigureAwait(false);
        using var response = await LandingTestRequests.SendPostLotAsync(client, landingId, LandingTestRequests.LotBodyJson(), LandingTestRequests.OfficerAuth, Guid.NewGuid().ToString()).ConfigureAwait(false);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var root = await LandingTestRequests.ReadJsonAsync(response).ConfigureAwait(false);
        return root.GetProperty("lotId").GetString()!;
    }
}
