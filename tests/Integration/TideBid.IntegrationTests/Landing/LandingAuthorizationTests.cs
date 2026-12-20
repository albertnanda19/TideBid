using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text.Json;
using Shouldly;

namespace TideBid.IntegrationTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-01")]
[Trait("Requirement", "NFR-09")]
public sealed class LandingAuthorizationTests
{
    [Fact]
    public async Task LandingEndpoints_WhenAnonymous_Return401ForAllMethods()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string landingId = Guid.NewGuid().ToString();

        using var post = await LandingTestRequests.SendPostAsync(client, LandingTestRequests.BodyJson(), auth: null, Guid.NewGuid().ToString());
        using var get = await LandingTestRequests.SendGetAsync(client, landingId, auth: null);
        using var put = await LandingTestRequests.SendPutAsync(client, landingId, LandingTestRequests.BodyJson(), auth: null, "\"1\"");

        post.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        get.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        put.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("fisher")]
    [InlineData("buyer")]
    [InlineData("auctioneer")]
    [InlineData("admin")]
    public async Task PostLanding_WithNonOfficerRole_Returns403(string role)
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendPostAsync(client, LandingTestRequests.BodyJson(), LandingTestRequests.Auth(role, $"{role}-1"), Guid.NewGuid().ToString());

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("fisher")]
    [InlineData("buyer")]
    [InlineData("auctioneer")]
    public async Task GetLanding_WithNonReaderRole_Returns403(string role)
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendGetAsync(client, Guid.NewGuid().ToString(), LandingTestRequests.Auth(role, $"{role}-1"));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("fisher")]
    [InlineData("buyer")]
    [InlineData("auctioneer")]
    [InlineData("admin")]
    public async Task PutLanding_WithNonOfficerRole_Returns403(string role)
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendPutAsync(client, Guid.NewGuid().ToString(), LandingTestRequests.BodyJson(), LandingTestRequests.Auth(role, $"{role}-1"), "\"1\"");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetLanding_WithAdminRole_Returns200()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        using var created = await LandingTestRequests.SendPostAsync(client, LandingTestRequests.BodyJson(), LandingTestRequests.OfficerAuth, Guid.NewGuid().ToString());
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var root = await LandingTestRequests.ReadJsonAsync(created);
        string landingId = root.GetProperty("landingId").GetString()!;

        using var response = await LandingTestRequests.SendGetAsync(client, landingId, LandingTestRequests.AdminAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        LandingTestRequests.RequiredHeader(response, "ETag").ShouldBe("\"1\"");
    }

    [Fact]
    public async Task PostLanding_WithOfficerWithoutSubject_Returns403SubjectRequired()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendPostAsync(client, LandingTestRequests.BodyJson(), LandingTestRequests.Auth("officer"), Guid.NewGuid().ToString());

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 403, "Idempotency.SubjectRequired");
    }

    [Fact]
    public async Task PutLanding_WithOfficerWithoutSubject_Returns403LandingSubjectRequired()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendPutAsync(client, Guid.NewGuid().ToString(), LandingTestRequests.BodyJson(), LandingTestRequests.Auth("officer"), "\"1\"");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 403, "Landing.SubjectRequired");
    }
}
