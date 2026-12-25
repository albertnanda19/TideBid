using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text.Json;
using Shouldly;

namespace TideBid.IntegrationTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-02")]
public sealed class LotOpenApiTests
{
    [Fact]
    public async Task GetOpenApiV1_WhenDevelopment_DescribesLotEndpoints()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var root = await LandingTestRequests.ReadJsonAsync(response);
        var paths = root.GetProperty("paths");
        var post = paths.GetProperty("/api/v1/landings/{landingId}/lots").GetProperty("post");
        var get = paths.GetProperty("/api/v1/lots/{lotId}").GetProperty("get");
        var label = paths.GetProperty("/api/v1/lots/{lotId}/label").GetProperty("get");

        post.GetProperty("summary").GetString().ShouldNotBeNullOrWhiteSpace();
        string description = post.GetProperty("description").GetString()!;
        description.ShouldContain("409");
        description.ShouldContain("Lot.VersionConflict");
        description.ShouldContain("new Idempotency-Key");
        post.GetProperty("responses").TryGetProperty("201", out _).ShouldBeTrue();
        post.GetProperty("responses").TryGetProperty("400", out _).ShouldBeTrue();
        post.GetProperty("responses").TryGetProperty("404", out _).ShouldBeTrue();
        post.GetProperty("responses").TryGetProperty("409", out _).ShouldBeTrue();
        post.GetProperty("responses").TryGetProperty("413", out _).ShouldBeTrue();
        post.GetProperty("responses").TryGetProperty("415", out _).ShouldBeTrue();
        post.GetProperty("responses").TryGetProperty("422", out _).ShouldBeTrue();
        post.GetProperty("responses").TryGetProperty("429", out _).ShouldBeTrue();
        AssertRequiredHeaderParameter(post, "Idempotency-Key");
        get.GetProperty("summary").GetString().ShouldNotBeNullOrWhiteSpace();
        get.GetProperty("responses").TryGetProperty("200", out _).ShouldBeTrue();
        get.GetProperty("responses").TryGetProperty("404", out _).ShouldBeTrue();
        label.GetProperty("summary").GetString().ShouldNotBeNullOrWhiteSpace();
        var labelResponses = label.GetProperty("responses");
        labelResponses.TryGetProperty("200", out var labelSuccess).ShouldBeTrue();
        string successContentType = labelSuccess.GetProperty("content").EnumerateObject().Select(property => property.Name).Single();
        successContentType.ShouldBe("application/pdf");
        labelResponses.TryGetProperty("400", out _).ShouldBeTrue();
        labelResponses.TryGetProperty("401", out _).ShouldBeTrue();
        labelResponses.TryGetProperty("403", out _).ShouldBeTrue();
        labelResponses.TryGetProperty("404", out _).ShouldBeTrue();
        labelResponses.TryGetProperty("429", out _).ShouldBeTrue();
        labelResponses.TryGetProperty("500", out _).ShouldBeTrue();
        var list = paths.GetProperty("/api/v1/lots").GetProperty("get");
        list.GetProperty("summary").GetString().ShouldNotBeNullOrWhiteSpace();
        var listResponses = list.GetProperty("responses");
        listResponses.TryGetProperty("200", out _).ShouldBeTrue();
        listResponses.TryGetProperty("400", out _).ShouldBeTrue();
        listResponses.TryGetProperty("401", out _).ShouldBeTrue();
        listResponses.TryGetProperty("403", out _).ShouldBeTrue();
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
}
