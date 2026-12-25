using System.Text;
using TideBid.IntegrationTests.Landing;

namespace TideBid.IntegrationTests.Auction;

internal static class AuctionSessionRequests
{
    public const string AuctioneerAuth = "auctioneer:auctioneer-1";

    public const string AuctioneerTwoAuth = "auctioneer:auctioneer-2";

    public static string ComposeBody(Guid lotId, long startingPricePerKgRupiah = 50000L, long priceStepPerKgRupiah = 5000L, int tickIntervalMilliseconds = 1000)
    {
        return $$"""{"lots":[{"lotId":"{{lotId}}","reservePricePerKgRupiah":1,"startingPricePerKgRupiah":{{startingPricePerKgRupiah}},"priceStepPerKgRupiah":{{priceStepPerKgRupiah}}}],"tickIntervalMilliseconds":{{tickIntervalMilliseconds}}}""";
    }

    public static async Task<HttpResponseMessage> SendComposeAsync(HttpClient client, string bodyJson, string? auth, string? idempotencyKey = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auction-sessions")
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

    public static async Task<HttpResponseMessage> SendGetAsync(HttpClient client, string sessionId, string? auth)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/auction-sessions/{sessionId}");
        AddAuthHeader(request, auth);
        return await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> SendCancelAsync(HttpClient client, string sessionId, string? auth, string? idempotencyKey = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/auction-sessions/{sessionId}/cancel");
        AddAuthHeader(request, auth);
        if (idempotencyKey is not null)
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public static async Task<Guid> SeedLotAsync(HttpClient client, long reservePricePerKg = 30000L)
    {
        using var landingResponse = await LandingTestRequests.SendPostAsync(client, LandingTestRequests.BodyJson(), LandingTestRequests.OfficerAuth, NewKey()).ConfigureAwait(false);
        landingResponse.EnsureSuccessStatusCode();
        var landingRoot = await LandingTestRequests.ReadJsonAsync(landingResponse).ConfigureAwait(false);
        string landingId = landingRoot.GetProperty("landingId").GetString()!;
        using var lotResponse = await LandingTestRequests.SendPostLotAsync(
            client,
            landingId,
            LandingTestRequests.LotBodyJson(reservePricePerKg: reservePricePerKg),
            LandingTestRequests.OfficerAuth,
            NewKey()).ConfigureAwait(false);
        lotResponse.EnsureSuccessStatusCode();
        var lotRoot = await LandingTestRequests.ReadJsonAsync(lotResponse).ConfigureAwait(false);
        return Guid.Parse(lotRoot.GetProperty("lotId").GetString()!);
    }

    public static string NewKey() => Guid.NewGuid().ToString("N");

    private static void AddAuthHeader(HttpRequestMessage request, string? auth)
    {
        if (auth is not null)
        {
            request.Headers.TryAddWithoutValidation(LandingTestAuthenticationHandler.HeaderName, auth);
        }
    }
}
