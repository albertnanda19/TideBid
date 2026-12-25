using System.Text;
using System.Text.Json;
using Shouldly;

namespace TideBid.IntegrationTests.Landing;

internal static class LandingTestRequests
{
    public const string OfficerAuth = "officer:officer-1";

    public const string AdminAuth = "admin:admin-1";

    public const string AuctioneerAuth = "auctioneer:auctioneer-1";

    public static string Auth(string role, string? subject = null) => subject is null ? role : $"{role}:{subject}";

    public static string BodyJson(
        string vesselName = "KM Sinar",
        string vesselRegistrationNumber = "REG-001",
        string skipperName = "Budi",
        string catchZoneCode = "571",
        string landedAt = "2026-01-02T03:00:00Z")
    {
        return JsonSerializer.Serialize(new Dictionary<string, string?>
        {
            ["vesselName"] = vesselName,
            ["vesselRegistrationNumber"] = vesselRegistrationNumber,
            ["skipperName"] = skipperName,
            ["catchZoneCode"] = catchZoneCode,
            ["landedAt"] = landedAt
        });
    }

    public static async Task<HttpResponseMessage> SendPostAsync(HttpClient client, string bodyJson, string? auth, string? idempotencyKey = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/landings")
        {
            Content = new StringContent(bodyJson, Encoding.UTF8, "application/json")
        };
        AddAuthHeader(request, auth);
        if (idempotencyKey is not null)
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> SendGetAsync(HttpClient client, string landingId, string? auth)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/landings/{landingId}");
        AddAuthHeader(request, auth);
        return await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> SendPutAsync(HttpClient client, string landingId, string bodyJson, string? auth, string? ifMatch = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/landings/{landingId}")
        {
            Content = new StringContent(bodyJson, Encoding.UTF8, "application/json")
        };
        AddAuthHeader(request, auth);
        if (ifMatch is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public static string LotBodyJson(
        string? speciesCode = "SKJ",
        string? grade = "A",
        decimal weightKg = 25.5m,
        long reservePricePerKg = 15000)
    {
        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["speciesCode"] = speciesCode,
            ["grade"] = grade,
            ["weightKg"] = weightKg,
            ["reservePricePerKg"] = reservePricePerKg,
            ["createdBy"] = "attacker",
            ["lotId"] = "00000000-0000-0000-0000-000000000000",
            ["version"] = 99
        });
    }

    public static async Task<HttpResponseMessage> SendPostLotAsync(HttpClient client, string landingId, string bodyJson, string? auth, string? idempotencyKey = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/landings/{landingId}/lots")
        {
            Content = new StringContent(bodyJson, Encoding.UTF8, "application/json")
        };
        AddAuthHeader(request, auth);
        if (idempotencyKey is not null)
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> SendGetLotAsync(HttpClient client, string lotId, string? auth)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/lots/{lotId}");
        AddAuthHeader(request, auth);
        return await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> SendGetLotsAsync(HttpClient client, string queryString, string? auth)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/lots{queryString}");
        AddAuthHeader(request, auth);
        return await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> SendGetLotLabelAsync(HttpClient client, string lotId, string? auth)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/lots/{lotId}/label");
        AddAuthHeader(request, auth);
        return await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        using var document = JsonDocument.Parse(body);
        return document.RootElement.Clone();
    }

    public static void AssertProblem(JsonElement root, int expectedStatus, string expectedCode)
    {
        root.GetProperty("status").GetInt32().ShouldBe(expectedStatus);
        root.GetProperty("code").GetString().ShouldBe(expectedCode);
        root.GetProperty("type").GetString().ShouldNotBeNullOrWhiteSpace();
        root.GetProperty("title").GetString().ShouldNotBeNullOrWhiteSpace();
        root.GetProperty("detail").GetString().ShouldNotBeNullOrWhiteSpace();
        root.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    public static string RequiredHeader(HttpResponseMessage response, string name)
    {
        response.Headers.TryGetValues(name, out var values).ShouldBeTrue();
        return string.Join(",", values!);
    }

    private static void AddAuthHeader(HttpRequestMessage request, string? auth)
    {
        if (auth is not null)
        {
            request.Headers.TryAddWithoutValidation(LandingTestAuthenticationHandler.HeaderName, auth);
        }
    }
}
