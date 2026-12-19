using System.Diagnostics.CodeAnalysis;
using Shouldly;
using TideBid.Web.Security;

namespace TideBid.UnitTests.Web;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Web")]
public sealed class KeycloakOptionsValidatorTests
{
    private readonly KeycloakOptionsValidator _validator = new();

    [Fact]
    public void Validate_WithAbsoluteAuthorityAndClientId_Succeeds()
    {
        var options = new KeycloakOptions
        {
            Authority = "https://keycloak.example/realms/tidebid",
            ClientId = "tidebid-web"
        };

        var result = _validator.Validate(null, options);

        result.Failed.ShouldBeFalse();
    }

    [Fact]
    public void Validate_WithEmptyAuthority_FailsWithAuthorityMessage()
    {
        var options = new KeycloakOptions { Authority = string.Empty, ClientId = "tidebid-web" };

        var result = _validator.Validate(null, options);

        result.Failed.ShouldBeTrue();
        result.Failures.ShouldContain(failure => failure.Contains("Keycloak:Authority", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_WithRelativeAuthority_Fails()
    {
        var options = new KeycloakOptions { Authority = "realms/tidebid", ClientId = "tidebid-web" };

        var result = _validator.Validate(null, options);

        result.Failed.ShouldBeTrue();
    }

    [Fact]
    public void Validate_WithEmptyClientId_Fails()
    {
        var options = new KeycloakOptions
        {
            Authority = "https://keycloak.example/realms/tidebid",
            ClientId = string.Empty
        };

        var result = _validator.Validate(null, options);

        result.Failed.ShouldBeTrue();
        result.Failures.ShouldContain(failure => failure.Contains("Keycloak:ClientId", StringComparison.Ordinal));
    }
}
