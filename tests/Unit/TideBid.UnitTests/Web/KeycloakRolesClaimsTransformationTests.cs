using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using Shouldly;
using TideBid.Web.Security;

namespace TideBid.UnitTests.Web;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Web")]
public sealed class KeycloakRolesClaimsTransformationTests
{
    private readonly KeycloakRolesClaimsTransformation _transformation = new();

    [Fact]
    public async Task TransformAsync_WithRealmAccessRoles_AddsRoleClaims()
    {
        var principal = CreatePrincipal("{\"roles\":[\"buyer\",\"admin\"]}");

        var result = await _transformation.TransformAsync(principal);

        result.FindAll(ClaimTypes.Role).Select(claim => claim.Value).ShouldBe(["buyer", "admin"]);
    }

    [Fact]
    public async Task TransformAsync_WhenRunTwice_DoesNotDuplicateRoles()
    {
        var principal = CreatePrincipal("{\"roles\":[\"buyer\"]}");

        var first = await _transformation.TransformAsync(principal);
        var second = await _transformation.TransformAsync(first);

        second.FindAll(ClaimTypes.Role).Count().ShouldBe(1);
    }

    [Fact]
    public async Task TransformAsync_WithMalformedRealmAccess_LeavesPrincipalUnchanged()
    {
        var principal = CreatePrincipal("not-json");

        var result = await _transformation.TransformAsync(principal);

        result.FindAll(ClaimTypes.Role).ShouldBeEmpty();
    }

    [Fact]
    public async Task TransformAsync_WithoutRealmAccessClaim_LeavesPrincipalUnchanged()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity());

        var result = await _transformation.TransformAsync(principal);

        result.FindAll(ClaimTypes.Role).ShouldBeEmpty();
    }

    private static ClaimsPrincipal CreatePrincipal(string realmAccessJson)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim("realm_access", realmAccessJson),
            new Claim("name", "Buyer One")
        ], "Keycloak");
        return new ClaimsPrincipal(identity);
    }
}
