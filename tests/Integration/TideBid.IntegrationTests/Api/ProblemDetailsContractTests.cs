using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text;
using System.Text.Json;
using Shouldly;
using TideBid.IntegrationTests.Landing;

namespace TideBid.IntegrationTests.Api;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Api")]
public sealed class ProblemDetailsContractTests
{
    [Fact]
    public async Task GetSystemProbe_WithoutToken_Returns401WithCodeTitleAndBearerChallenge()
    {
        using var factory = new TideBidApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/v1/system/probe", UriKind.Relative), TestContext.Current.CancellationToken);

        ((int)response.StatusCode).ShouldBe(401);
        response.Headers.TryGetValues("WWW-Authenticate", out var challenges).ShouldBeTrue();
        string.Join(",", challenges!).ShouldContain("Bearer");
        await AssertProblemAsync(response, 401, "Request.Unauthenticated", "Unauthorized");
    }

    [Fact]
    public async Task PostLanding_WithoutAuthentication_Returns401WithCode()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendPostAsync(client, LandingTestRequests.BodyJson(), auth: null, Guid.NewGuid().ToString());

        await AssertProblemAsync(response, 401, "Request.Unauthenticated", "Unauthorized");
    }

    [Fact]
    public async Task PostLanding_WithNonOfficerRole_Returns403WithCode()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendPostAsync(client, LandingTestRequests.BodyJson(), LandingTestRequests.Auth("fisher", "fisher-1"), Guid.NewGuid().ToString());

        await AssertProblemAsync(response, 403, "Request.Forbidden", "Forbidden");
    }

    [Fact]
    public async Task GetUnknownRoute_Returns404WithCode()
    {
        using var factory = new TideBidApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/v1/unknown-resource", UriKind.Relative), TestContext.Current.CancellationToken);

        await AssertProblemAsync(response, 404, "Request.NotFound", "Not Found");
    }

    [Fact]
    public async Task GetLanding_WhenLandingMissing_Returns404WithBusinessCodeAndReasonPhraseTitle()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendGetAsync(client, Guid.NewGuid().ToString(), LandingTestRequests.OfficerAuth);

        await AssertProblemAsync(response, 404, "Landing.NotFound", "Not Found");
    }

    [Fact]
    public async Task DeleteLanding_Returns405WithCode()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/landings/{Guid.NewGuid()}");
        request.Headers.TryAddWithoutValidation(LandingTestAuthenticationHandler.HeaderName, LandingTestRequests.OfficerAuth);

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        await AssertProblemAsync(response, 405, "Request.MethodNotAllowed", "Method Not Allowed");
    }

    [Fact]
    public async Task PostLanding_WithTextPlainContent_Returns415WithCodeAndLeavesNoStoredRecord()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        string key = Guid.NewGuid().ToString();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/landings")
        {
            Content = new StringContent("{}", Encoding.UTF8, "text/plain")
        };
        request.Headers.TryAddWithoutValidation(LandingTestAuthenticationHandler.HeaderName, LandingTestRequests.OfficerAuth);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", key);

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        await AssertProblemAsync(response, 415, "Request.UnsupportedMediaType", "Unsupported Media Type");
        factory.IdempotencyStore.RecordCount.ShouldBe(0);

        using var retry = await LandingTestRequests.SendPostAsync(client, LandingTestRequests.BodyJson(), LandingTestRequests.OfficerAuth, key);
        retry.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task PutLanding_WithoutIfMatch_Returns428WithReasonPhraseTitleAndBusinessCode()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        using var created = await LandingTestRequests.SendPostAsync(client, LandingTestRequests.BodyJson(), LandingTestRequests.OfficerAuth, Guid.NewGuid().ToString());
        string landingId = (await LandingTestRequests.ReadJsonAsync(created)).GetProperty("landingId").GetString()!;

        using var response = await LandingTestRequests.SendPutAsync(client, landingId, LandingTestRequests.BodyJson(vesselName: "KM Baru"), LandingTestRequests.OfficerAuth);

        await AssertProblemAsync(response, 428, "Landing.IfMatchRequired", "Precondition Required");
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, int expectedStatus, string expectedCode, string expectedTitle)
    {
        ((int)response.StatusCode).ShouldBe(expectedStatus);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        body.ShouldNotContain("Exception", Case.Insensitive);
        body.ShouldNotContain("TideBid.", Case.Insensitive);
        body.ShouldNotContain("/Users/", Case.Insensitive);
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        root.GetProperty("status").GetInt32().ShouldBe(expectedStatus);
        root.GetProperty("code").GetString().ShouldBe(expectedCode);
        root.GetProperty("title").GetString().ShouldBe(expectedTitle);
        root.GetProperty("detail").GetString().ShouldNotBeNullOrWhiteSpace();
        root.GetProperty("type").GetString().ShouldBe($"https://httpstatuses.com/{expectedStatus}");
        root.GetProperty("instance").GetString().ShouldNotBeNullOrWhiteSpace();
        root.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
    }
}
