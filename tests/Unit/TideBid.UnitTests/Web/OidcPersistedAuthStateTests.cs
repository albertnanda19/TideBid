using System.Security.Claims;
using System.Text.Json;
using Shouldly;
using TideBid.Web.Security;
using ClientState = TideBid.Web.Client.Security.PersistedAuthenticationState;
using ServerState = TideBid.Web.Security.PersistedAuthenticationState;

namespace TideBid.UnitTests.Web;

[Trait("Category", "Web")]
public sealed class OidcPersistedAuthStateTests
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task TransformAsync_WithOidcIdTokenPrincipal_AddsRoleClaim()
    {
        var principal = CreateOidcIdTokenPrincipal();
        var transformation = new KeycloakRolesClaimsTransformation();

        var result = await transformation.TransformAsync(principal);

        result.Identity!.Name.ShouldBe("Buyer Test");
        result.IsInRole("buyer").ShouldBeTrue();
        result.FindAll(ClaimTypes.Role).Select(claim => claim.Value).ShouldBe(["buyer"]);
    }

    [Fact]
    public async Task PersistedChain_FromOidcPrincipal_PreservesNameAndRoleOnly()
    {
        var principal = CreateOidcIdTokenPrincipal();
        var transformation = new KeycloakRolesClaimsTransformation();
        var transformed = await transformation.TransformAsync(principal);
        var serverState = ServerState.FromPrincipal(transformed);
        string json = JsonSerializer.Serialize(serverState, _jsonOptions);

        using var document = JsonDocument.Parse(json);
        string[] propertyNames = document.RootElement.EnumerateObject().Select(property => property.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray();
        propertyNames.ShouldBe(["name", "roles"]);

        var clientState = JsonSerializer.Deserialize<ClientState>(json, _jsonOptions);
        var result = clientState!.ToPrincipal();

        result.Identity!.IsAuthenticated.ShouldBeTrue();
        result.Identity.Name.ShouldBe("Buyer Test");
        result.FindAll(ClaimTypes.Role).Select(claim => claim.Value).ShouldBe(["buyer"]);
    }

    [Fact]
    public void RealmRolesMapper_IncludesRealmRolesInIdToken()
    {
        string path = Path.Combine(FindRepositoryRoot(), "infra/keycloak/tidebid-realm.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var rolesScope = document.RootElement.GetProperty("clientScopes").EnumerateArray()
            .Single(scope => scope.GetProperty("name").GetString() == "roles");
        var mapper = rolesScope.GetProperty("protocolMappers").EnumerateArray()
            .Single(m => m.GetProperty("protocolMapper").GetString() == "oidc-usermodel-realm-role-mapper");
        var config = mapper.GetProperty("config");

        config.GetProperty("access.token.claim").GetString().ShouldBe("true");
        config.GetProperty("id.token.claim").GetString().ShouldBe("true");
        config.GetProperty("claim.name").GetString().ShouldBe("realm_access.roles");
    }

    private static ClaimsPrincipal CreateOidcIdTokenPrincipal()
    {
        var claims = new List<Claim>
        {
            new Claim("sub", "3fa85f64-5717-4562-b3fc-2c963f66afa6"),
            new Claim("name", "Buyer Test"),
            new Claim("preferred_username", "buyer01"),
            new Claim("realm_access", "{\"roles\":[\"buyer\"]}")
        };
        var identity = new ClaimsIdentity(claims, "Cookies", "name", ClaimTypes.Role);
        return new ClaimsPrincipal(identity);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "TideBid.slnx")))
        {
            directory = directory.Parent;
        }

        directory.ShouldNotBeNull("Repository root containing TideBid.slnx must be found from the test output directory.");

        return directory.FullName;
    }
}
