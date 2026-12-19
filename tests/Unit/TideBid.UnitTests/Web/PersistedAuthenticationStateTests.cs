using System.Security.Claims;
using System.Text.Json;
using Shouldly;
using ClientState = TideBid.Web.Client.Security.PersistedAuthenticationState;
using ServerState = TideBid.Web.Security.PersistedAuthenticationState;

namespace TideBid.UnitTests.Web;

[Trait("Category", "Web")]
public sealed class PersistedAuthenticationStateTests
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public void FromPrincipal_WithAuthenticatedPrincipal_ReturnsNameAndRoles()
    {
        var principal = CreateAuthenticatedPrincipal("Buyer One", "buyer", "admin");

        var state = ServerState.FromPrincipal(principal);

        state.ShouldNotBeNull();
        state!.Name.ShouldBe("Buyer One");
        state.Roles.ShouldBe(["buyer", "admin"]);
    }

    [Fact]
    public void FromPrincipal_WithAnonymousPrincipal_ReturnsNull()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity());

        var state = ServerState.FromPrincipal(principal);

        state.ShouldBeNull();
    }

    [Fact]
    public void RoundTrip_ServerStateToClientPrincipal_PreservesNameAndRoles()
    {
        var principal = CreateAuthenticatedPrincipal("Buyer One", "buyer", "admin");
        var serverState = ServerState.FromPrincipal(principal);
        string json = JsonSerializer.Serialize(serverState, _jsonOptions);

        var clientState = JsonSerializer.Deserialize<ClientState>(json, _jsonOptions);
        var result = clientState!.ToPrincipal();

        result.Identity!.IsAuthenticated.ShouldBeTrue();
        result.Identity.Name.ShouldBe("Buyer One");
        result.FindAll(ClaimTypes.Role).Select(claim => claim.Value).ShouldBe(["buyer", "admin"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ToPrincipal_WithEmptyName_ReturnsAnonymousPrincipal(string? name)
    {
        var state = new ClientState(name, ["buyer"]);

        var result = state.ToPrincipal();

        result.Identity!.IsAuthenticated.ShouldBeFalse();
        result.FindAll(ClaimTypes.Role).ShouldBeEmpty();
    }

    [Fact]
    public void ToPrincipal_WithDuplicateAndBlankRoles_FiltersAndDeduplicatesRoles()
    {
        var state = new ClientState("Buyer One", ["buyer", "buyer", string.Empty, "   ", null!]);

        var result = state.ToPrincipal();

        result.Identity!.IsAuthenticated.ShouldBeTrue();
        result.FindAll(ClaimTypes.Role).Select(claim => claim.Value).ShouldBe(["buyer"]);
    }

    [Fact]
    public void ToPrincipal_WithNameAndNoRoles_ReturnsAuthenticatedPrincipalWithoutRoles()
    {
        var state = new ClientState("Buyer One", null);

        var result = state.ToPrincipal();

        result.Identity!.IsAuthenticated.ShouldBeTrue();
        result.Identity.Name.ShouldBe("Buyer One");
        result.FindAll(ClaimTypes.Role).ShouldBeEmpty();
    }

    private static ClaimsPrincipal CreateAuthenticatedPrincipal(string name, params string[] roles)
    {
        var claims = new List<Claim> { new Claim(ClaimTypes.Name, name) };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Keycloak"));
    }
}
