using System.Diagnostics.CodeAnalysis;
using System.Net;
using Shouldly;

namespace TideBid.IntegrationTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-02")]
[Trait("Requirement", "NFR-09")]
public sealed class LotAuthorizationTests
{
    [Fact]
    public async Task LotEndpoints_WhenAnonymous_Return401ForAllMethods()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = Guid.NewGuid().ToString();
        string lotId = Guid.NewGuid().ToString();

        using var post = await LandingTestRequests.SendPostLotAsync(client, landingId, LandingTestRequests.LotBodyJson(), auth: null, Guid.NewGuid().ToString());
        using var get = await LandingTestRequests.SendGetLotAsync(client, lotId, auth: null);

        post.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        get.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("fisher")]
    [InlineData("buyer")]
    [InlineData("auctioneer")]
    [InlineData("admin")]
    public async Task PostLot_WithNonOfficerRole_Returns403(string role)
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = await CreateLandingAsync(client);

        using var response = await LandingTestRequests.SendPostLotAsync(client, landingId, LandingTestRequests.LotBodyJson(), LandingTestRequests.Auth(role, $"{role}-1"), Guid.NewGuid().ToString());

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("fisher")]
    [InlineData("buyer")]
    public async Task GetLot_WithNonReaderRole_Returns403(string role)
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string lotId = await CreateLotAsync(client);

        using var response = await LandingTestRequests.SendGetLotAsync(client, lotId, LandingTestRequests.Auth(role, $"{role}-1"));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    [Trait("Requirement", "FR-03")]
    public async Task GetLot_WithAuctioneerRole_Returns200()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string lotId = await CreateLotAsync(client);

        using var response = await LandingTestRequests.SendGetLotAsync(client, lotId, LandingTestRequests.AuctioneerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        LandingTestRequests.RequiredHeader(response, "ETag").ShouldBe("\"2\"");
    }

    [Fact]
    public async Task GetLot_WithAdminRole_Returns200()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string lotId = await CreateLotAsync(client);

        using var response = await LandingTestRequests.SendGetLotAsync(client, lotId, LandingTestRequests.AdminAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        LandingTestRequests.RequiredHeader(response, "ETag").ShouldBe("\"2\"");
    }

    [Fact]
    public async Task PostLot_WithOfficerWithoutSubject_Returns403SubjectRequired()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = await CreateLandingAsync(client);

        using var response = await LandingTestRequests.SendPostLotAsync(client, landingId, LandingTestRequests.LotBodyJson(), LandingTestRequests.Auth("officer"), Guid.NewGuid().ToString());

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 403, "Idempotency.SubjectRequired");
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
