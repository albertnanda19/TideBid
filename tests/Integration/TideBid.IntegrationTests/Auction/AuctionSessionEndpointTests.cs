using System.Diagnostics.CodeAnalysis;
using System.Net;
using Shouldly;
using TideBid.IntegrationTests.Landing;
using TideBid.IntegrationTests.Messaging;

namespace TideBid.IntegrationTests.Auction;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Auction")]
[Trait("Requirement", "FR-03")]
public sealed class AuctionSessionEndpointTests
{
    [Fact]
    public async Task Compose_WithValidBodyByAuctioneer_Returns201WithLocationETagAndServerReserveSnapshot()
    {
        using var factory = new AuctionTestApiFactory();
        using var client = factory.CreateClient();
        var lotId = await AuctionSessionRequests.SeedLotAsync(client);

        using var response = await AuctionSessionRequests.SendComposeAsync(client, AuctionSessionRequests.ComposeBody(lotId), AuctionSessionRequests.AuctioneerAuth, AuctionSessionRequests.NewKey());

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        LandingTestRequests.RequiredHeader(response, "ETag").ShouldBe("\"1\"");
        var root = await LandingTestRequests.ReadJsonAsync(response);
        string sessionId = root.GetProperty("auctionSessionId").GetString()!;
        LandingTestRequests.RequiredHeader(response, "Location").ShouldBe($"/api/v1/auction-sessions/{sessionId}");
        root.GetProperty("tickIntervalMilliseconds").GetInt32().ShouldBe(1000);
        root.GetProperty("composedBy").GetString().ShouldBe("auctioneer-1");
        root.GetProperty("isCancelled").GetBoolean().ShouldBeFalse();
        var lot = root.GetProperty("lots")[0];
        lot.GetProperty("lotId").GetString().ShouldBe(lotId.ToString());
        lot.GetProperty("reservePricePerKgRupiah").GetInt64().ShouldBe(30000L);
        lot.GetProperty("startingPricePerKgRupiah").GetInt64().ShouldBe(50000L);
        await OutboxTestHost.WaitUntilAsync(
            () => AuctionSessionEventRecorder.ComposedCount(Guid.Parse(sessionId)) == 1,
            "composed event delivery");
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("buyer:buyer-1", HttpStatusCode.Forbidden)]
    [InlineData("officer:officer-1", HttpStatusCode.Forbidden)]
    [InlineData("fisher:fisher-1", HttpStatusCode.Forbidden)]
    [InlineData("admin:admin-1", HttpStatusCode.Forbidden)]
    [InlineData("auctioneer", HttpStatusCode.Forbidden)]
    public async Task Compose_WithWrongRole_Returns401Or403(string? auth, HttpStatusCode expectedStatus)
    {
        using var factory = new AuctionTestApiFactory();
        using var client = factory.CreateClient();
        var lotId = await AuctionSessionRequests.SeedLotAsync(client);

        using var response = await AuctionSessionRequests.SendComposeAsync(client, AuctionSessionRequests.ComposeBody(lotId), auth, AuctionSessionRequests.NewKey());

        response.StatusCode.ShouldBe(expectedStatus);
        if (expectedStatus == HttpStatusCode.Forbidden && auth == "auctioneer")
        {
            LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 403, "Idempotency.SubjectRequired");
        }
    }

    [Fact]
    public async Task Compose_WithoutIdempotencyKey_Returns400KeyMissing()
    {
        using var factory = new AuctionTestApiFactory();
        using var client = factory.CreateClient();
        var lotId = await AuctionSessionRequests.SeedLotAsync(client);

        using var response = await AuctionSessionRequests.SendComposeAsync(client, AuctionSessionRequests.ComposeBody(lotId), AuctionSessionRequests.AuctioneerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 400, "Idempotency.KeyMissing");
    }

    [Fact]
    public async Task Compose_WithSameKeyAndBodyTwice_ReplaysStoredResponseAndExecutesOnce()
    {
        using var factory = new AuctionTestApiFactory();
        using var client = factory.CreateClient();
        var lotId = await AuctionSessionRequests.SeedLotAsync(client);
        string body = AuctionSessionRequests.ComposeBody(lotId);
        string key = AuctionSessionRequests.NewKey();

        using var first = await AuctionSessionRequests.SendComposeAsync(client, body, AuctionSessionRequests.AuctioneerAuth, key);
        string firstBody = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var second = await AuctionSessionRequests.SendComposeAsync(client, body, AuctionSessionRequests.AuctioneerAuth, key);
        string secondBody = await second.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.StatusCode.ShouldBe(HttpStatusCode.Created);
        secondBody.ShouldBe(firstBody);
        LandingTestRequests.RequiredHeader(second, "Idempotency-Replayed").ShouldBe("true");
        LandingTestRequests.RequiredHeader(second, "ETag").ShouldBe("\"1\"");
        factory.Sessions.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Compose_WithUnknownLot_Returns404AndStoresNothing()
    {
        using var factory = new AuctionTestApiFactory();
        using var client = factory.CreateClient();
        var knownLotId = await AuctionSessionRequests.SeedLotAsync(client);
        string body = $$"""{"lots":[{"lotId":"{{knownLotId}}","startingPricePerKgRupiah":50000,"priceStepPerKgRupiah":5000},{"lotId":"{{Guid.NewGuid()}}","startingPricePerKgRupiah":50000,"priceStepPerKgRupiah":5000}],"tickIntervalMilliseconds":1000}""";

        using var response = await AuctionSessionRequests.SendComposeAsync(client, body, AuctionSessionRequests.AuctioneerAuth, AuctionSessionRequests.NewKey());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 404, "AuctionSession.LotNotFound");
        factory.Sessions.ShouldBeEmpty();
        factory.Locks.ShouldBeEmpty();
    }

    [Fact]
    public async Task Compose_WhenLotAlreadyInActiveSession_Returns409WithAuctionCode()
    {
        using var factory = new AuctionTestApiFactory();
        using var client = factory.CreateClient();
        var lotId = await AuctionSessionRequests.SeedLotAsync(client);
        using var first = await AuctionSessionRequests.SendComposeAsync(client, AuctionSessionRequests.ComposeBody(lotId), AuctionSessionRequests.AuctioneerAuth, AuctionSessionRequests.NewKey());
        first.StatusCode.ShouldBe(HttpStatusCode.Created);

        using var second = await AuctionSessionRequests.SendComposeAsync(client, AuctionSessionRequests.ComposeBody(lotId), AuctionSessionRequests.AuctioneerTwoAuth, AuctionSessionRequests.NewKey());

        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(second), 409, "AuctionSession.LotAlreadyInActiveSession");
        factory.Sessions.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Compose_WithTickIntervalTooSmall_Returns400()
    {
        using var factory = new AuctionTestApiFactory();
        using var client = factory.CreateClient();
        var lotId = await AuctionSessionRequests.SeedLotAsync(client);

        using var response = await AuctionSessionRequests.SendComposeAsync(client, AuctionSessionRequests.ComposeBody(lotId, tickIntervalMilliseconds: 99), AuctionSessionRequests.AuctioneerAuth, AuctionSessionRequests.NewKey());

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 400, "AuctionSession.TickIntervalTooSmall");
    }

    [Fact]
    public async Task Compose_WhenStartingPriceEqualsServerReserve_Returns400()
    {
        using var factory = new AuctionTestApiFactory();
        using var client = factory.CreateClient();
        var lotId = await AuctionSessionRequests.SeedLotAsync(client);

        using var response = await AuctionSessionRequests.SendComposeAsync(client, AuctionSessionRequests.ComposeBody(lotId, startingPricePerKgRupiah: 30000L), AuctionSessionRequests.AuctioneerAuth, AuctionSessionRequests.NewKey());

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 400, "AuctionSession.StartingPriceNotAboveReservePrice");
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("buyer:buyer-1", HttpStatusCode.Forbidden)]
    [InlineData("officer:officer-1", HttpStatusCode.Forbidden)]
    [InlineData("auctioneer:auctioneer-1", HttpStatusCode.OK)]
    [InlineData("admin:admin-1", HttpStatusCode.OK)]
    public async Task Get_WithRole_ReturnsExpectedStatusAndETag(string? auth, HttpStatusCode expectedStatus)
    {
        using var factory = new AuctionTestApiFactory();
        using var client = factory.CreateClient();
        var lotId = await AuctionSessionRequests.SeedLotAsync(client);
        using var created = await AuctionSessionRequests.SendComposeAsync(client, AuctionSessionRequests.ComposeBody(lotId), AuctionSessionRequests.AuctioneerAuth, AuctionSessionRequests.NewKey());
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var createdRoot = await LandingTestRequests.ReadJsonAsync(created);
        string sessionId = createdRoot.GetProperty("auctionSessionId").GetString()!;

        using var response = await AuctionSessionRequests.SendGetAsync(client, sessionId, auth);

        response.StatusCode.ShouldBe(expectedStatus);
        if (expectedStatus == HttpStatusCode.OK)
        {
            LandingTestRequests.RequiredHeader(response, "ETag").ShouldBe("\"1\"");
        }
    }

    [Fact]
    public async Task Get_WithUnknownSession_Returns404()
    {
        using var factory = new AuctionTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await AuctionSessionRequests.SendGetAsync(client, Guid.NewGuid().ToString(), AuctionSessionRequests.AuctioneerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 404, "AuctionSession.NotFound");
    }

    [Fact]
    public async Task Get_WithInvalidId_Returns400()
    {
        using var factory = new AuctionTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await AuctionSessionRequests.SendGetAsync(client, "not-a-guid", AuctionSessionRequests.AuctioneerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 400, "AuctionSession.IdInvalid");
    }

    [Fact]
    public async Task Cancel_WithValidAuctioneer_Returns200WithNewETagReleasesLotsAndPublishesEvent()
    {
        using var factory = new AuctionTestApiFactory();
        using var client = factory.CreateClient();
        var lotId = await AuctionSessionRequests.SeedLotAsync(client);
        using var created = await AuctionSessionRequests.SendComposeAsync(client, AuctionSessionRequests.ComposeBody(lotId), AuctionSessionRequests.AuctioneerAuth, AuctionSessionRequests.NewKey());
        var createdRoot = await LandingTestRequests.ReadJsonAsync(created);
        string sessionId = createdRoot.GetProperty("auctionSessionId").GetString()!;

        using var response = await AuctionSessionRequests.SendCancelAsync(client, sessionId, AuctionSessionRequests.AuctioneerTwoAuth, AuctionSessionRequests.NewKey());

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        LandingTestRequests.RequiredHeader(response, "ETag").ShouldBe("\"2\"");
        var root = await LandingTestRequests.ReadJsonAsync(response);
        root.GetProperty("isCancelled").GetBoolean().ShouldBeTrue();
        root.GetProperty("cancelledBy").GetString().ShouldBe("auctioneer-2");
        root.GetProperty("cancelledAtUtc").GetString().ShouldNotBeNullOrWhiteSpace();
        factory.Locks.ShouldBeEmpty();
        await OutboxTestHost.WaitUntilAsync(
            () => AuctionSessionEventRecorder.CancelledCount(Guid.Parse(sessionId)) == 1,
            "cancelled event delivery");

        using var fetched = await AuctionSessionRequests.SendGetAsync(client, sessionId, AuctionSessionRequests.AuctioneerAuth);
        fetched.StatusCode.ShouldBe(HttpStatusCode.OK);
        LandingTestRequests.RequiredHeader(fetched, "ETag").ShouldBe("\"2\"");
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("buyer:buyer-1", HttpStatusCode.Forbidden)]
    [InlineData("admin:admin-1", HttpStatusCode.Forbidden)]
    [InlineData("officer:officer-1", HttpStatusCode.Forbidden)]
    public async Task Cancel_WithWrongRole_Returns401Or403(string? auth, HttpStatusCode expectedStatus)
    {
        using var factory = new AuctionTestApiFactory();
        using var client = factory.CreateClient();
        var lotId = await AuctionSessionRequests.SeedLotAsync(client);
        using var created = await AuctionSessionRequests.SendComposeAsync(client, AuctionSessionRequests.ComposeBody(lotId), AuctionSessionRequests.AuctioneerAuth, AuctionSessionRequests.NewKey());
        var createdRoot = await LandingTestRequests.ReadJsonAsync(created);
        string sessionId = createdRoot.GetProperty("auctionSessionId").GetString()!;

        using var response = await AuctionSessionRequests.SendCancelAsync(client, sessionId, auth, AuctionSessionRequests.NewKey());

        response.StatusCode.ShouldBe(expectedStatus);
    }

    [Fact]
    public async Task Cancel_WithoutIdempotencyKey_Returns400KeyMissing()
    {
        using var factory = new AuctionTestApiFactory();
        using var client = factory.CreateClient();
        var lotId = await AuctionSessionRequests.SeedLotAsync(client);
        using var created = await AuctionSessionRequests.SendComposeAsync(client, AuctionSessionRequests.ComposeBody(lotId), AuctionSessionRequests.AuctioneerAuth, AuctionSessionRequests.NewKey());
        var createdRoot = await LandingTestRequests.ReadJsonAsync(created);
        string sessionId = createdRoot.GetProperty("auctionSessionId").GetString()!;

        using var response = await AuctionSessionRequests.SendCancelAsync(client, sessionId, AuctionSessionRequests.AuctioneerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 400, "Idempotency.KeyMissing");
    }

    [Fact]
    public async Task Cancel_WhenAlreadyCancelled_Returns409WithAuctionCode()
    {
        using var factory = new AuctionTestApiFactory();
        using var client = factory.CreateClient();
        var lotId = await AuctionSessionRequests.SeedLotAsync(client);
        using var created = await AuctionSessionRequests.SendComposeAsync(client, AuctionSessionRequests.ComposeBody(lotId), AuctionSessionRequests.AuctioneerAuth, AuctionSessionRequests.NewKey());
        var createdRoot = await LandingTestRequests.ReadJsonAsync(created);
        string sessionId = createdRoot.GetProperty("auctionSessionId").GetString()!;
        using var firstCancel = await AuctionSessionRequests.SendCancelAsync(client, sessionId, AuctionSessionRequests.AuctioneerAuth, AuctionSessionRequests.NewKey());
        firstCancel.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var secondCancel = await AuctionSessionRequests.SendCancelAsync(client, sessionId, AuctionSessionRequests.AuctioneerTwoAuth, AuctionSessionRequests.NewKey());

        secondCancel.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(secondCancel), 409, "AuctionSession.AlreadyCancelled");
    }

    [Fact]
    public async Task Cancel_WithUnknownSession_Returns404()
    {
        using var factory = new AuctionTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await AuctionSessionRequests.SendCancelAsync(client, Guid.NewGuid().ToString(), AuctionSessionRequests.AuctioneerAuth, AuctionSessionRequests.NewKey());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 404, "AuctionSession.NotFound");
    }

    [Fact]
    public async Task Cancel_ThenComposeSameLotAgain_Returns201()
    {
        using var factory = new AuctionTestApiFactory();
        using var client = factory.CreateClient();
        var lotId = await AuctionSessionRequests.SeedLotAsync(client);
        using var created = await AuctionSessionRequests.SendComposeAsync(client, AuctionSessionRequests.ComposeBody(lotId), AuctionSessionRequests.AuctioneerAuth, AuctionSessionRequests.NewKey());
        var createdRoot = await LandingTestRequests.ReadJsonAsync(created);
        string sessionId = createdRoot.GetProperty("auctionSessionId").GetString()!;
        using var cancelled = await AuctionSessionRequests.SendCancelAsync(client, sessionId, AuctionSessionRequests.AuctioneerAuth, AuctionSessionRequests.NewKey());
        cancelled.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var recomposed = await AuctionSessionRequests.SendComposeAsync(client, AuctionSessionRequests.ComposeBody(lotId), AuctionSessionRequests.AuctioneerAuth, AuctionSessionRequests.NewKey());

        recomposed.StatusCode.ShouldBe(HttpStatusCode.Created);
        factory.Sessions.Count.ShouldBe(2);
    }

    [Fact]
    public async Task GetOpenApiV1_WhenDevelopment_DescribesAuctionSessionEndpoints()
    {
        using var factory = new AuctionTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var root = await LandingTestRequests.ReadJsonAsync(response);
        var paths = root.GetProperty("paths");
        var post = paths.GetProperty("/api/v1/auction-sessions").GetProperty("post");
        var get = paths.GetProperty("/api/v1/auction-sessions/{sessionId}").GetProperty("get");
        var cancel = paths.GetProperty("/api/v1/auction-sessions/{sessionId}/cancel").GetProperty("post");

        post.GetProperty("summary").GetString().ShouldNotBeNullOrWhiteSpace();
        post.GetProperty("responses").TryGetProperty("201", out _).ShouldBeTrue();
        post.GetProperty("responses").TryGetProperty("404", out _).ShouldBeTrue();
        post.GetProperty("responses").TryGetProperty("409", out _).ShouldBeTrue();
        get.GetProperty("summary").GetString().ShouldNotBeNullOrWhiteSpace();
        get.GetProperty("responses").TryGetProperty("200", out _).ShouldBeTrue();
        cancel.GetProperty("summary").GetString().ShouldNotBeNullOrWhiteSpace();
        cancel.GetProperty("responses").TryGetProperty("200", out _).ShouldBeTrue();
        cancel.GetProperty("responses").TryGetProperty("409", out _).ShouldBeTrue();
    }
}
