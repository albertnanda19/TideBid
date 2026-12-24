using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text;
using System.Text.Json;
using Shouldly;

namespace TideBid.IntegrationTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-02")]
public sealed class LotKestrelTests
{
    private const int OneMiB = 1024 * 1024;

    [Fact]
    public async Task PostLot_WithBodyOverOneMiB_Returns413BodyTooLargeAndLeavesNoClaim()
    {
        using var host = await StartHostAsync();
        string landingId = await CreateLandingAsync(host.Client);
        string key = NewKey();
        int recordsBefore = host.IdempotencyStore.RecordCount;

        using var response = await LandingTestRequests.SendPostLotAsync(host.Client, landingId, HugeBody(), LandingTestRequests.OfficerAuth, key);

        await AssertProblemAsync(response, 413, "Request.BodyTooLarge", "Payload Too Large", "The request body is too large.");
        host.IdempotencyStore.RecordCount.ShouldBe(recordsBefore);
        host.LotRepository.LotCount.ShouldBe(0);

        using var retry = await LandingTestRequests.SendPostLotAsync(host.Client, landingId, LandingTestRequests.LotBodyJson(), LandingTestRequests.OfficerAuth, key);
        retry.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task PostLot_WithMalformedJson_Returns400BadRequestAndLeavesNoClaim()
    {
        using var host = await StartHostAsync();
        string landingId = await CreateLandingAsync(host.Client);
        string key = NewKey();
        int recordsBefore = host.IdempotencyStore.RecordCount;

        using var response = await LandingTestRequests.SendPostLotAsync(host.Client, landingId, "{", LandingTestRequests.OfficerAuth, key);

        await AssertProblemAsync(response, 400, "Request.BadRequest", "Bad Request", "The request is invalid.");
        host.IdempotencyStore.RecordCount.ShouldBe(recordsBefore);

        using var retry = await LandingTestRequests.SendPostLotAsync(host.Client, landingId, LandingTestRequests.LotBodyJson(), LandingTestRequests.OfficerAuth, key);
        retry.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task PostLot_WithTextPlainContent_Returns415AndLeavesNoClaim()
    {
        using var host = await StartHostAsync();
        string landingId = await CreateLandingAsync(host.Client);
        string key = NewKey();
        int recordsBefore = host.IdempotencyStore.RecordCount;
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/landings/{landingId}/lots")
        {
            Content = new StringContent("{}", Encoding.UTF8, "text/plain")
        };
        request.Headers.TryAddWithoutValidation(LandingTestAuthenticationHandler.HeaderName, LandingTestRequests.OfficerAuth);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", key);

        using var response = await host.Client.SendAsync(request, TestContext.Current.CancellationToken);

        await AssertProblemAsync(response, 415, "Request.UnsupportedMediaType", "Unsupported Media Type", "The request content type is not supported.");
        host.IdempotencyStore.RecordCount.ShouldBe(recordsBefore);

        using var retry = await LandingTestRequests.SendPostLotAsync(host.Client, landingId, LandingTestRequests.LotBodyJson(), LandingTestRequests.OfficerAuth, key);
        retry.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private static string NewKey() => Guid.NewGuid().ToString();

    private static string HugeBody() =>
        "{\"speciesCode\":\"SKJ\",\"grade\":\"A\",\"weightKg\":25.5,\"reservePricePerKg\":15000,\"pad\":\"" + new string('x', OneMiB) + "\"}";

    private static async Task<KestrelLandingTestHost> StartHostAsync()
    {
        var host = new KestrelLandingTestHost();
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
