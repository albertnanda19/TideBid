using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Aspire.Hosting.Testing;
using Shouldly;

namespace TideBid.EndToEndTests;

[Collection(AspireStackCollectionDefinition.CollectionName)]
[Trait("Category", "EndToEnd")]
public sealed class StackSmokeTests
{
    private readonly AspireStackFixture _fixture;

    public StackSmokeTests(AspireStackFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        _fixture = fixture;
    }

    [Fact]
    public async Task InfrastructureResources_WhenStackStarts_AreRunning()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        foreach (string resource in AspireStackFixture.ExpectedInfrastructureResources)
        {
            await _fixture.WaitForRunningAsync(resource, timeout.Token);
        }
    }

    [Fact]
    public async Task HttpResources_WhenStackStarts_AreHealthy()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        foreach (string resource in AspireStackFixture.ExpectedHttpResources)
        {
            await _fixture.WaitForHealthyAsync(resource, timeout.Token);
        }
    }

    [Fact]
    public async Task SimulatorResources_WhenStackStarts_AreRunning()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        foreach (string resource in AspireStackFixture.ExpectedSimulatorResources)
        {
            await _fixture.WaitForRunningAsync(resource, timeout.Token);
        }
    }

    [Fact]
    public async Task GetHealth_ForHttpResources_WhenStackIsHealthy_ReturnsHealthy()
    {
        var token = TestContext.Current.CancellationToken;

        foreach (string resource in AspireStackFixture.ExpectedHttpResources)
        {
            using var client = _fixture.App.CreateHttpClient(resource);

            using var response = await client.GetAsync(Relative("/health"), token);

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await response.Content.ReadAsStringAsync(token)).ShouldBe("Healthy");
        }
    }

    [Fact]
    public async Task GetWebRoot_WhenStackIsHealthy_ReturnsOk()
    {
        using var client = _fixture.App.CreateHttpClient("web");

        using var response = await client.GetAsync(Relative("/"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetSystemProbe_WithoutToken_ReturnsProblemDetails401WithTraceId()
    {
        using var client = _fixture.App.CreateHttpClient("api");

        using var response = await client.GetAsync(
            Relative("/api/v1/system/probe"),
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");

        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(body);
        document.RootElement.GetProperty("status").GetInt32().ShouldBe((int)HttpStatusCode.Unauthorized);
        document.RootElement.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task GetSystemProbe_WithSimulatorToken_ReturnsOk()
    {
        var token = TestContext.Current.CancellationToken;
        string accessToken = await _fixture.GetSimulatorAccessTokenAsync(token);

        using var client = CreateAuthenticatedClient(accessToken);
        using var response = await client.GetAsync(Relative("/api/v1/system/probe"), token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetSystemProbe_WithDevCliToken_ReturnsOk()
    {
        var token = TestContext.Current.CancellationToken;
        string accessToken = await _fixture.GetDevCliAccessTokenAsync(token);

        using var client = CreateAuthenticatedClient(accessToken);
        using var response = await client.GetAsync(Relative("/api/v1/system/probe"), token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task NegotiateAuctionHub_WithoutToken_ReturnsUnauthorized()
    {
        using var client = _fixture.App.CreateHttpClient("api");

        using var response = await client.PostAsync(
            Relative("/hubs/auction/negotiate?negotiateVersion=1"),
            content: null,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task NegotiateAuctionHub_WithSimulatorToken_ReturnsOk()
    {
        var token = TestContext.Current.CancellationToken;
        string accessToken = await _fixture.GetSimulatorAccessTokenAsync(token);

        using var client = CreateAuthenticatedClient(accessToken);
        using var response = await client.PostAsync(
            Relative("/hubs/auction/negotiate?negotiateVersion=1"),
            content: null,
            token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private HttpClient CreateAuthenticatedClient(string accessToken)
    {
        var client = _fixture.App.CreateHttpClient("api");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    private static Uri Relative(string path) => new(path, UriKind.Relative);
}
