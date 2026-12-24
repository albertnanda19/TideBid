using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text;
using Shouldly;

namespace TideBid.IntegrationTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-02")]
public sealed class LotLabelKestrelTests
{
    [Fact]
    public async Task GetLotLabel_WhenLotExistsOverKestrel_ReturnsPdfAttachment()
    {
        using var host = new KestrelLandingTestHost();
        await host.StartAsync();
        string lotId = await CreateLotAsync(host.Client);

        using var response = await LandingTestRequests.SendGetLotLabelAsync(host.Client, lotId, LandingTestRequests.OfficerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/pdf");
        var disposition = response.Content.Headers.ContentDisposition;
        disposition.ShouldNotBeNull();
        disposition.DispositionType.ShouldBe("attachment");
        disposition.FileName.ShouldBe($"lot-{lotId}-label.pdf");
        byte[] body = await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
        Encoding.Latin1.GetString(body[..5]).ShouldBe("%PDF-");
    }

    [Fact]
    public async Task GetLotLabel_WhenLotMissingOverKestrel_Returns404NotFound()
    {
        using var host = new KestrelLandingTestHost();
        await host.StartAsync();

        using var response = await LandingTestRequests.SendGetLotLabelAsync(host.Client, Guid.NewGuid().ToString(), LandingTestRequests.OfficerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 404, "Lot.NotFound");
    }

    private static async Task<string> CreateLandingAsync(HttpClient client)
    {
        using var response = await LandingTestRequests.SendPostAsync(client, LandingTestRequests.BodyJson(), LandingTestRequests.OfficerAuth, Guid.NewGuid().ToString()).ConfigureAwait(false);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var root = await LandingTestRequests.ReadJsonAsync(response).ConfigureAwait(false);
        return root.GetProperty("landingId").GetString()!;
    }

    private static async Task<string> CreateLotAsync(HttpClient client)
    {
        string landingId = await CreateLandingAsync(client).ConfigureAwait(false);
        using var response = await LandingTestRequests.SendPostLotAsync(client, landingId, LandingTestRequests.LotBodyJson(), LandingTestRequests.OfficerAuth, Guid.NewGuid().ToString()).ConfigureAwait(false);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var root = await LandingTestRequests.ReadJsonAsync(response).ConfigureAwait(false);
        return root.GetProperty("lotId").GetString()!;
    }
}
