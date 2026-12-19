using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Shouldly;

namespace TideBid.IntegrationTests.Api;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Api")]
public sealed class ApiSkeletonTests
{
    [Fact]
    public async Task GetHealth_WhenDevelopment_ReturnsHealthy()
    {
        using var factory = new TideBidApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Relative("/health"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe("Healthy");
    }

    [Fact]
    public async Task GetOpenApiV1_WhenDevelopment_ReturnsVersionedDocument()
    {
        using var factory = new TideBidApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Relative("/openapi/v1.json"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(body);
        string[] paths = document.RootElement.GetProperty("paths").EnumerateObject().Select(path => path.Name).ToArray();
        paths.ShouldContain("/api/v1/system/probe");
    }

    [Fact]
    public async Task GetUnknownRoute_ReturnsProblemDetails404()
    {
        using var factory = new TideBidApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Relative("/api/v1/unknown-resource"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(body);
        AssertProblemDetails(document.RootElement, (int)HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetSystemProbe_WithoutToken_ReturnsProblemDetails401()
    {
        using var factory = new TideBidApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Relative("/api/v1/system/probe"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(body);
        AssertProblemDetails(document.RootElement, (int)HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetScalar_WhenDevelopment_ReturnsApiReference()
    {
        using var factory = new TideBidApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Relative("/scalar"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.Contains("scalar", StringComparison.OrdinalIgnoreCase).ShouldBeTrue();
    }

    [Fact]
    public async Task GetScalarAndOpenApi_WhenProduction_ReturnProblemDetails404()
    {
        using var factory = new TideBidApiFactory(Environments.Production);
        using var client = factory.CreateClient();

        using var scalarResponse = await client.GetAsync(Relative("/scalar"), TestContext.Current.CancellationToken);
        using var openApiResponse = await client.GetAsync(Relative("/openapi/v1.json"), TestContext.Current.CancellationToken);

        scalarResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        openApiResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        string body = await scalarResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(body);
        AssertProblemDetails(document.RootElement, (int)HttpStatusCode.NotFound);
    }

    private static Uri Relative(string path) => new(path, UriKind.Relative);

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
