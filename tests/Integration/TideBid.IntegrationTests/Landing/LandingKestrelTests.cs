using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Shouldly;

namespace TideBid.IntegrationTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-01")]
public sealed class LandingKestrelTests
{
    private const int OneMiB = 1024 * 1024;

    [Fact]
    public async Task PostLanding_WithBodyOverOneMiB_Returns413BodyTooLargeAndLeavesNoClaim()
    {
        using var host = await StartHostAsync();
        string key = NewKey();

        using var response = await LandingTestRequests.SendPostAsync(host.Client, HugeBody(), LandingTestRequests.OfficerAuth, key);

        await AssertProblemAsync(response, 413, "Request.BodyTooLarge", "Payload Too Large", "The request body is too large.");
        host.IdempotencyStore.RecordCount.ShouldBe(0);

        using var retry = await LandingTestRequests.SendPostAsync(host.Client, LandingTestRequests.BodyJson(), LandingTestRequests.OfficerAuth, key);
        retry.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task PutLanding_WithBodyOverOneMiB_Returns413BodyTooLarge()
    {
        using var host = await StartHostAsync();
        string landingId = await CreateLandingAsync(host.Client);

        using var response = await LandingTestRequests.SendPutAsync(host.Client, landingId, HugeBody(), LandingTestRequests.OfficerAuth, "\"1\"");

        await AssertProblemAsync(response, 413, "Request.BodyTooLarge", "Payload Too Large", "The request body is too large.");
        host.LandingRepository.LandingCount.ShouldBe(1);
    }

    [Fact]
    public async Task PostLanding_WithMalformedJson_Returns400BadRequestAndLeavesNoClaim()
    {
        using var host = await StartHostAsync();
        string key = NewKey();

        using var response = await LandingTestRequests.SendPostAsync(host.Client, "{", LandingTestRequests.OfficerAuth, key);

        await AssertProblemAsync(response, 400, "Request.BadRequest", "Bad Request", "The request is invalid.");
        host.IdempotencyStore.RecordCount.ShouldBe(0);

        using var retry = await LandingTestRequests.SendPostAsync(host.Client, LandingTestRequests.BodyJson(), LandingTestRequests.OfficerAuth, key);
        retry.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task PostLanding_WithMalformedJsonInProduction_Returns400BadRequestAndLeavesNoClaim()
    {
        using var host = await StartHostAsync(Environments.Production);
        string key = NewKey();

        using var response = await LandingTestRequests.SendPostAsync(host.Client, "{", LandingTestRequests.OfficerAuth, key);

        await AssertProblemAsync(response, 400, "Request.BadRequest", "Bad Request", "The request is invalid.");
        host.IdempotencyStore.RecordCount.ShouldBe(0);

        using var retry = await LandingTestRequests.SendPostAsync(host.Client, LandingTestRequests.BodyJson(), LandingTestRequests.OfficerAuth, key);
        retry.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task PostLanding_WithEmptyBody_Returns400VesselNameRequired()
    {
        using var host = await StartHostAsync();

        using var response = await LandingTestRequests.SendPostAsync(host.Client, string.Empty, LandingTestRequests.OfficerAuth, NewKey());

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 400, "Landing.VesselNameRequired");
    }

    [Fact]
    public async Task PostLanding_WithJsonNull_Returns400VesselNameRequired()
    {
        using var host = await StartHostAsync();

        using var response = await LandingTestRequests.SendPostAsync(host.Client, "null", LandingTestRequests.OfficerAuth, NewKey());

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var root = await LandingTestRequests.ReadJsonAsync(response);
        LandingTestRequests.AssertProblem(root, 400, "Landing.VesselNameRequired");
        root.GetProperty("title").GetString().ShouldBe("Bad Request");
        root.GetProperty("errors").TryGetProperty("Landing.VesselNameRequired", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task PutLanding_WithMalformedJson_Returns400BadRequest()
    {
        using var host = await StartHostAsync();
        string landingId = await CreateLandingAsync(host.Client);

        using var response = await LandingTestRequests.SendPutAsync(host.Client, landingId, "{", LandingTestRequests.OfficerAuth, "\"1\"");

        await AssertProblemAsync(response, 400, "Request.BadRequest", "Bad Request", "The request is invalid.");
        host.LandingRepository.LandingCount.ShouldBe(1);
    }

    [Fact]
    public async Task PostLanding_WithTextPlainContent_Returns415AndLeavesNoClaim()
    {
        using var host = await StartHostAsync();
        string key = NewKey();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/landings")
        {
            Content = new StringContent("{}", Encoding.UTF8, "text/plain")
        };
        request.Headers.TryAddWithoutValidation(LandingTestAuthenticationHandler.HeaderName, LandingTestRequests.OfficerAuth);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", key);

        using var response = await host.Client.SendAsync(request, TestContext.Current.CancellationToken);

        await AssertProblemAsync(response, 415, "Request.UnsupportedMediaType", "Unsupported Media Type", "The request content type is not supported.");
        host.IdempotencyStore.RecordCount.ShouldBe(0);

        using var retry = await LandingTestRequests.SendPostAsync(host.Client, LandingTestRequests.BodyJson(), LandingTestRequests.OfficerAuth, key);
        retry.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private static string NewKey() => Guid.NewGuid().ToString();

    private static string HugeBody() =>
        "{\"vesselName\":\"KM Sinar\",\"vesselRegistrationNumber\":\"REG-001\",\"skipperName\":\"Budi\",\"catchZoneCode\":\"571\",\"landedAt\":\"2026-01-02T03:00:00Z\",\"pad\":\"" + new string('x', OneMiB) + "\"}";

    private static async Task<KestrelLandingTestHost> StartHostAsync(string? environment = null)
    {
        var host = new KestrelLandingTestHost(environment);
        await host.StartAsync().ConfigureAwait(false);
        return host;
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, int expectedStatus, string expectedCode, string expectedTitle, string expectedDetail)
    {
        ((int)response.StatusCode).ShouldBe(expectedStatus);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        body.ShouldNotContain("1048576", Case.Insensitive);
        body.ShouldNotContain("Exception", Case.Insensitive);
        body.ShouldNotContain("TideBid.", Case.Insensitive);
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        root.GetProperty("status").GetInt32().ShouldBe(expectedStatus);
        root.GetProperty("code").GetString().ShouldBe(expectedCode);
        root.GetProperty("title").GetString().ShouldBe(expectedTitle);
        root.GetProperty("detail").GetString().ShouldBe(expectedDetail);
        root.GetProperty("type").GetString().ShouldBe($"https://httpstatuses.com/{expectedStatus}");
        root.GetProperty("instance").GetString().ShouldNotBeNullOrWhiteSpace();
        root.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    private static async Task<string> CreateLandingAsync(HttpClient client)
    {
        using var response = await LandingTestRequests.SendPostAsync(client, LandingTestRequests.BodyJson(), LandingTestRequests.OfficerAuth, NewKey()).ConfigureAwait(false);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var root = await LandingTestRequests.ReadJsonAsync(response).ConfigureAwait(false);
        return root.GetProperty("landingId").GetString()!;
    }
}
