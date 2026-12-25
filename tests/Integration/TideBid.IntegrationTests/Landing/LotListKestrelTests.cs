using System.Diagnostics.CodeAnalysis;
using System.Net;
using Shouldly;

namespace TideBid.IntegrationTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-03")]
public sealed class LotListKestrelTests
{
    [Fact]
    public async Task ListLots_WithAuctioneer_Returns200OverKestrel()
    {
        using var host = new KestrelLandingTestHost();
        await host.StartAsync();
        string landingId = await CreateLandingAsync(host.Client);
        using var created = await LandingTestRequests.SendPostLotAsync(host.Client, landingId, LandingTestRequests.LotBodyJson(), LandingTestRequests.OfficerAuth, Guid.NewGuid().ToString());
        created.StatusCode.ShouldBe(HttpStatusCode.Created);

        using var response = await LandingTestRequests.SendGetLotsAsync(host.Client, string.Empty, LandingTestRequests.AuctioneerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var root = await LandingTestRequests.ReadJsonAsync(response);
        root.GetProperty("totalCount").GetInt32().ShouldBe(1);
        var item = root.GetProperty("items")[0];
        item.GetProperty("status").GetString().ShouldBe("Available");
        item.GetProperty("vesselName").GetString().ShouldBe("KM Sinar");
    }

    [Fact]
    public async Task ListLots_WithOfficer_Returns403OverKestrel()
    {
        using var host = new KestrelLandingTestHost();
        await host.StartAsync();

        using var response = await LandingTestRequests.SendGetLotsAsync(host.Client, string.Empty, LandingTestRequests.OfficerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static async Task<string> CreateLandingAsync(HttpClient client)
    {
        using var response = await LandingTestRequests.SendPostAsync(client, LandingTestRequests.BodyJson(), LandingTestRequests.OfficerAuth, Guid.NewGuid().ToString()).ConfigureAwait(false);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var root = await LandingTestRequests.ReadJsonAsync(response).ConfigureAwait(false);
        return root.GetProperty("landingId").GetString()!;
    }
}
