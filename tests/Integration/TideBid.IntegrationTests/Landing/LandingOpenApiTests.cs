using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text.Json;
using Shouldly;

namespace TideBid.IntegrationTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-01")]
public sealed class LandingOpenApiTests
{
    [Fact]
    public async Task GetOpenApiV1_WhenDevelopment_DescribesLandingEndpoints()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var root = await LandingTestRequests.ReadJsonAsync(response);
        var paths = root.GetProperty("paths");
        var post = paths.GetProperty("/api/v1/landings").GetProperty("post");
        var get = paths.GetProperty("/api/v1/landings/{landingId}").GetProperty("get");
        var put = paths.GetProperty("/api/v1/landings/{landingId}").GetProperty("put");

        post.GetProperty("summary").GetString().ShouldNotBeNullOrWhiteSpace();
        post.GetProperty("description").GetString().ShouldNotBeNullOrWhiteSpace();
        post.GetProperty("responses").TryGetProperty("201", out _).ShouldBeTrue();
        post.GetProperty("responses").TryGetProperty("400", out _).ShouldBeTrue();
        post.GetProperty("responses").TryGetProperty("409", out _).ShouldBeTrue();
        post.GetProperty("responses").TryGetProperty("415", out _).ShouldBeTrue();
        post.GetProperty("responses").TryGetProperty("422", out _).ShouldBeTrue();
        AssertRequiredHeaderParameter(post, "Idempotency-Key");
        AssertHeaderParameter(put, "If-Match");
        put.GetProperty("responses").TryGetProperty("200", out _).ShouldBeTrue();
        put.GetProperty("responses").TryGetProperty("428", out _).ShouldBeTrue();
        get.GetProperty("responses").TryGetProperty("200", out _).ShouldBeTrue();
        get.GetProperty("responses").TryGetProperty("404", out _).ShouldBeTrue();
    }

    private static void AssertRequiredHeaderParameter(JsonElement operation, string name)
    {
        bool found = false;
        foreach (var parameter in operation.GetProperty("parameters").EnumerateArray())
        {
            if (string.Equals(parameter.GetProperty("name").GetString(), name, StringComparison.Ordinal)
                && string.Equals(parameter.GetProperty("in").GetString(), "header", StringComparison.Ordinal))
            {
                parameter.GetProperty("required").GetBoolean().ShouldBeTrue();
                found = true;
            }
        }

        found.ShouldBeTrue();
    }

    private static void AssertHeaderParameter(JsonElement operation, string name)
    {
        bool found = false;
        foreach (var parameter in operation.GetProperty("parameters").EnumerateArray())
        {
            if (string.Equals(parameter.GetProperty("name").GetString(), name, StringComparison.Ordinal)
                && string.Equals(parameter.GetProperty("in").GetString(), "header", StringComparison.Ordinal))
            {
                found = true;
            }
        }

        found.ShouldBeTrue();
    }
}
