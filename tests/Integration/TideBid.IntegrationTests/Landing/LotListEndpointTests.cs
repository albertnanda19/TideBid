using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text.Json;
using Shouldly;

namespace TideBid.IntegrationTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-03")]
[Trait("Requirement", "NFR-09")]
public sealed class LotListEndpointTests
{
    [Fact]
    public async Task ListLots_WithAuctioneer_ReturnsDefaultPageDescendingWithLandingFields()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        await SeedThreeLotsAsync(factory, client);

        using var response = await LandingTestRequests.SendGetLotsAsync(client, string.Empty, LandingTestRequests.AuctioneerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var root = await LandingTestRequests.ReadJsonAsync(response);
        root.GetProperty("page").GetInt32().ShouldBe(1);
        root.GetProperty("pageSize").GetInt32().ShouldBe(20);
        root.GetProperty("totalCount").GetInt32().ShouldBe(3);
        var items = root.GetProperty("items");
        items.GetArrayLength().ShouldBe(3);
        items[0].GetProperty("speciesCode").GetString().ShouldBe("BET");
        var first = items[2];
        first.GetProperty("status").GetString().ShouldBe("Available");
        first.GetProperty("vesselName").GetString().ShouldBe("KM Sinar");
        first.GetProperty("catchZoneCode").GetString().ShouldBe("571");
        first.GetProperty("landedAtUtc").GetString().ShouldBe("2026-01-02T03:00:00+00:00");
        first.GetProperty("speciesEnglishName").GetString().ShouldBe("Skipjack Tuna");
        first.GetProperty("grade").GetString().ShouldBe("A");
        first.GetProperty("version").GetInt64().ShouldBe(2L);
    }

    [Fact]
    public async Task ListLots_WithAdmin_Returns200()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        await SeedThreeLotsAsync(factory, client);

        using var response = await LandingTestRequests.SendGetLotsAsync(client, string.Empty, LandingTestRequests.AdminAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ListLots_WhenAnonymous_Returns401()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendGetLotsAsync(client, string.Empty, auth: null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 401, "Request.Unauthenticated");
    }

    [Theory]
    [InlineData("officer")]
    [InlineData("fisher")]
    [InlineData("buyer")]
    public async Task ListLots_WithNonAuctionRole_Returns403(string role)
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        await SeedThreeLotsAsync(factory, client);

        using var response = await LandingTestRequests.SendGetLotsAsync(client, string.Empty, LandingTestRequests.Auth(role, $"{role}-1"));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 403, "Request.Forbidden");
    }

    [Fact]
    public async Task ListLots_WithPaging_ReturnsRequestedPage()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        await SeedThreeLotsAsync(factory, client);

        using var response = await LandingTestRequests.SendGetLotsAsync(client, "?page=2&pageSize=2", LandingTestRequests.AuctioneerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var root = await LandingTestRequests.ReadJsonAsync(response);
        root.GetProperty("page").GetInt32().ShouldBe(2);
        root.GetProperty("pageSize").GetInt32().ShouldBe(2);
        root.GetProperty("totalCount").GetInt32().ShouldBe(3);
        var items = root.GetProperty("items");
        items.GetArrayLength().ShouldBe(1);
        items[0].GetProperty("speciesCode").GetString().ShouldBe("SKJ");
    }

    [Fact]
    public async Task ListLots_WithAscendingSort_ReturnsOldestFirst()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        await SeedThreeLotsAsync(factory, client);

        using var response = await LandingTestRequests.SendGetLotsAsync(client, "?sort=createdAtUtc", LandingTestRequests.AuctioneerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var items = (await LandingTestRequests.ReadJsonAsync(response)).GetProperty("items");
        items[0].GetProperty("speciesCode").GetString().ShouldBe("SKJ");
        items[2].GetProperty("speciesCode").GetString().ShouldBe("BET");
    }

    [Theory]
    [InlineData("Available", 3)]
    [InlineData("Scheduled", 0)]
    public async Task ListLots_WithStatusFilter_ReturnsMatchingItems(string status, int expectedCount)
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();
        await SeedThreeLotsAsync(factory, client);

        using var response = await LandingTestRequests.SendGetLotsAsync(client, $"?status={status}", LandingTestRequests.AuctioneerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var root = await LandingTestRequests.ReadJsonAsync(response);
        root.GetProperty("totalCount").GetInt32().ShouldBe(expectedCount);
        root.GetProperty("items").GetArrayLength().ShouldBe(expectedCount);
    }

    [Theory]
    [InlineData("?page=0", "Lot.PageInvalid")]
    [InlineData("?page=-1", "Lot.PageInvalid")]
    [InlineData("?pageSize=0", "Lot.PageSizeInvalid")]
    [InlineData("?pageSize=101", "Lot.PageSizeInvalid")]
    [InlineData("?sort=vesselName", "Lot.SortInvalid")]
    [InlineData("?status=Sold", "Lot.StatusInvalid")]
    public async Task ListLots_WithInvalidValue_Returns400StableCode(string queryString, string expectedCode)
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendGetLotsAsync(client, queryString, LandingTestRequests.AuctioneerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 400, expectedCode);
    }

    [Fact]
    public async Task ListLots_WithNonNumericPage_Returns400BadRequest()
    {
        using var factory = new LandingTestApiFactory();
        using var client = factory.CreateClient();

        using var response = await LandingTestRequests.SendGetLotsAsync(client, "?page=abc", LandingTestRequests.AuctioneerAuth);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        LandingTestRequests.AssertProblem(await LandingTestRequests.ReadJsonAsync(response), 400, "Request.BadRequest");
    }

    private static async Task SeedThreeLotsAsync(LandingTestApiFactory factory, HttpClient client)
    {
        string landingId = await CreateLandingAsync(client).ConfigureAwait(false);
        foreach (string speciesCode in new[] { "SKJ", "YFT", "BET" })
        {
            factory.TimeProvider.Advance(TimeSpan.FromMinutes(1));
            using var response = await LandingTestRequests.SendPostLotAsync(
                client,
                landingId,
                LandingTestRequests.LotBodyJson(speciesCode: speciesCode),
                LandingTestRequests.OfficerAuth,
                Guid.NewGuid().ToString()).ConfigureAwait(false);
            response.StatusCode.ShouldBe(HttpStatusCode.Created);
        }
    }

    private static async Task<string> CreateLandingAsync(HttpClient client)
    {
        using var response = await LandingTestRequests.SendPostAsync(client, LandingTestRequests.BodyJson(), LandingTestRequests.OfficerAuth, Guid.NewGuid().ToString()).ConfigureAwait(false);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var root = await LandingTestRequests.ReadJsonAsync(response).ConfigureAwait(false);
        return root.GetProperty("landingId").GetString()!;
    }
}
