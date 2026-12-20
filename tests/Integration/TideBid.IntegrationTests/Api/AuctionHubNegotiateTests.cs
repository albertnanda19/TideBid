using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text.Json;
using Shouldly;

namespace TideBid.IntegrationTests.Api;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Api")]
public sealed class AuctionHubNegotiateTests
{
    [Fact]
    public async Task PostNegotiate_WithoutToken_Returns401()
    {
        using var factory = new HubTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await SendNegotiateAsync(client, mode: null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PostNegotiate_WithSubjectClaim_Returns200()
    {
        using var factory = new HubTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await SendNegotiateAsync(client, HubTestAuthenticationHandler.WithSubject);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(body);
        document.RootElement.GetProperty("connectionId").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task PostNegotiate_WithoutSubjectClaim_Returns403ProblemDetails()
    {
        using var factory = new HubTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await SendNegotiateAsync(client, HubTestAuthenticationHandler.WithoutSubject);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(body);
        AssertProblemDetails(document.RootElement, (int)HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PostNegotiate_WithWhitespaceSubjectClaim_Returns403ProblemDetails()
    {
        using var factory = new HubTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await SendNegotiateAsync(client, HubTestAuthenticationHandler.WhitespaceSubject);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(body);
        AssertProblemDetails(document.RootElement, (int)HttpStatusCode.Forbidden);
    }

    private static async Task<HttpResponseMessage> SendNegotiateAsync(HttpClient client, string? mode)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/hubs/auction/negotiate?negotiateVersion=1", UriKind.Relative));
        if (mode is not null)
        {
            request.Headers.Add(HubTestAuthenticationHandler.HeaderName, mode);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static void AssertProblemDetails(JsonElement root, int expectedStatus)
    {
        root.GetProperty("status").GetInt32().ShouldBe(expectedStatus);
        root.GetProperty("type").GetString().ShouldNotBeNullOrWhiteSpace();
        root.GetProperty("title").GetString().ShouldNotBeNullOrWhiteSpace();
        root.GetProperty("detail").GetString().ShouldNotBeNullOrWhiteSpace();
        root.GetProperty("instance").GetString().ShouldNotBeNullOrWhiteSpace();
        root.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
    }
}
