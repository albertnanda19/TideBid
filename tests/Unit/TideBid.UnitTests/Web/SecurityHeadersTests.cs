using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using TideBid.Web.Security;

namespace TideBid.UnitTests.Web;

[Trait("Category", "Web")]
public sealed class SecurityHeadersTests
{
    private const string TestOrigin = "https://keycloak.example:8443";

    [Fact]
    public void CreateContentSecurityPolicy_WithNonce_ContainsNonceTokenInScriptSrc()
    {
        string policy = SecurityHeadersExtensions.CreateContentSecurityPolicy("test-nonce-value", TestOrigin);

        GetScriptSrcTokens(policy).ShouldContain("'nonce-test-nonce-value'");
    }

    [Fact]
    public void CreateContentSecurityPolicy_WithAnyNonce_HasNoUnsafeInlineOrEvalTokenInScriptSrc()
    {
        string policy = SecurityHeadersExtensions.CreateContentSecurityPolicy(SecurityHeadersExtensions.CreateNonce(), TestOrigin);

        string[] tokens = GetScriptSrcTokens(policy);

        tokens.ShouldNotContain("'unsafe-inline'");
        tokens.ShouldNotContain("'unsafe-eval'");
        tokens.ShouldContain("'wasm-unsafe-eval'");
        tokens.ShouldContain("'self'");
    }

    [Fact]
    public void CreateContentSecurityPolicy_WithNonceAndAuthorityOrigin_BuildsExactPolicy()
    {
        string policy = SecurityHeadersExtensions.CreateContentSecurityPolicy("test-nonce-value", TestOrigin);

        policy.ShouldBe("default-src 'self'; script-src 'self' 'wasm-unsafe-eval' 'nonce-test-nonce-value'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self' data:; connect-src 'self' ws: wss:; frame-ancestors 'none'; base-uri 'self'; form-action 'self' https://keycloak.example:8443");
    }

    [Fact]
    public void CreateContentSecurityPolicy_FormAction_ContainsOnlySelfAndAuthorityOrigin()
    {
        string policy = SecurityHeadersExtensions.CreateContentSecurityPolicy("test-nonce-value", TestOrigin);

        string[] tokens = GetDirectiveTokens(policy, "form-action");

        tokens.ShouldBe(["'self'", TestOrigin]);
        tokens.ShouldNotContain("*");
    }

    [Theory]
    [InlineData("https://keycloak.example/realms/tidebid", "https://keycloak.example")]
    [InlineData("http://localhost:54321/realms/tidebid/", "http://localhost:54321")]
    [InlineData("https://keycloak.example:8443/realms/tidebid?tenant=one#section", "https://keycloak.example:8443")]
    public void CreateAuthorityOrigin_WithAbsoluteHttpAuthority_ReturnsSchemeAndHostOrigin(string authority, string expectedOrigin)
    {
        string origin = SecurityHeadersExtensions.CreateAuthorityOrigin(authority);

        origin.ShouldBe(expectedOrigin);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("realms/tidebid")]
    [InlineData("/realms/tidebid")]
    [InlineData("keycloak.example")]
    [InlineData("ftp://keycloak.example/realms/tidebid")]
    public void CreateAuthorityOrigin_WithInvalidAuthority_ThrowsArgumentExceptionNamingKeycloakAuthority(string authority)
    {
        Action act = () => SecurityHeadersExtensions.CreateAuthorityOrigin(authority);

        var exception = act.ShouldThrow<ArgumentException>();
        exception.Message.ShouldContain("Keycloak:Authority");
    }

    [Fact]
    public void CreateContentSecurityPolicy_WithDifferentAuthorities_ChangesOnlyFormActionOrigin()
    {
        string firstOrigin = SecurityHeadersExtensions.CreateAuthorityOrigin("https://first-keycloak.example/realms/tidebid");
        string secondOrigin = SecurityHeadersExtensions.CreateAuthorityOrigin("http://second-keycloak.example:8080/realms/tidebid");

        string firstPolicy = SecurityHeadersExtensions.CreateContentSecurityPolicy("test-nonce-value", firstOrigin);
        string secondPolicy = SecurityHeadersExtensions.CreateContentSecurityPolicy("test-nonce-value", secondOrigin);

        GetDirectiveTokens(firstPolicy, "form-action").ShouldBe(["'self'", "https://first-keycloak.example"]);
        GetDirectiveTokens(secondPolicy, "form-action").ShouldBe(["'self'", "http://second-keycloak.example:8080"]);
        firstPolicy.Replace(firstOrigin, string.Empty, StringComparison.Ordinal).ShouldBe(secondPolicy.Replace(secondOrigin, string.Empty, StringComparison.Ordinal));
        GetDirectiveTokens(firstPolicy, "connect-src").ShouldBe(GetDirectiveTokens(secondPolicy, "connect-src"));
    }

    [Fact]
    public void CreateNonce_TwoCalls_ProduceDifferentNonEmptyNonces()
    {
        string first = SecurityHeadersExtensions.CreateNonce();
        string second = SecurityHeadersExtensions.CreateNonce();

        first.ShouldNotBe(second);
        first.Length.ShouldBe(43);
        second.Length.ShouldBe(43);
    }

    [Fact]
    public async Task UseSecurityHeaders_TwoRequests_EachGetsUniqueNonceMatchingItsHeader()
    {
        var services = new ServiceCollection()
            .AddSingleton<IOptions<KeycloakOptions>>(Options.Create(new KeycloakOptions
            {
                Authority = "https://keycloak.example:8443/realms/tidebid",
                ClientId = "tidebid-web"
            }))
            .BuildServiceProvider();
        var builder = new ApplicationBuilder(services);
        builder.UseSecurityHeaders();
        builder.Run(_ => Task.CompletedTask);
        var pipeline = builder.Build();

        var firstContext = new DefaultHttpContext();
        await pipeline(firstContext);
        var secondContext = new DefaultHttpContext();
        await pipeline(secondContext);

        string? firstNonce = SecurityHeadersExtensions.GetNonce(firstContext);
        string? secondNonce = SecurityHeadersExtensions.GetNonce(secondContext);
        string firstPolicy = firstContext.Response.Headers[SecurityHeadersExtensions.ContentSecurityPolicyHeader].ToString();
        string secondPolicy = secondContext.Response.Headers[SecurityHeadersExtensions.ContentSecurityPolicyHeader].ToString();

        firstNonce.ShouldNotBeNullOrWhiteSpace();
        secondNonce.ShouldNotBeNullOrWhiteSpace();
        secondNonce.ShouldNotBe(firstNonce);
        firstPolicy.ShouldContain($"'nonce-{firstNonce}'");
        secondPolicy.ShouldContain($"'nonce-{secondNonce}'");
        GetScriptSrcTokens(firstPolicy).ShouldNotContain("'unsafe-inline'");
        GetScriptSrcTokens(firstPolicy).ShouldNotContain("'unsafe-eval'");
        GetDirectiveTokens(firstPolicy, "form-action").ShouldBe(["'self'", TestOrigin]);
        GetDirectiveTokens(secondPolicy, "form-action").ShouldBe(["'self'", TestOrigin]);
    }

    [Fact]
    public void UseSecurityHeaders_WithInvalidAuthority_ThrowsAtStartup()
    {
        var services = new ServiceCollection()
            .AddSingleton<IOptions<KeycloakOptions>>(Options.Create(new KeycloakOptions
            {
                Authority = "realms/tidebid",
                ClientId = "tidebid-web"
            }))
            .BuildServiceProvider();
        var builder = new ApplicationBuilder(services);

        Action act = () => builder.UseSecurityHeaders();

        act.ShouldThrow<ArgumentException>();
    }

    private static string[] GetScriptSrcTokens(string policy)
    {
        return GetDirectiveTokens(policy, "script-src");
    }

    private static string[] GetDirectiveTokens(string policy, string directiveName)
    {
        string directive = policy
            .Split(';')
            .Select(segment => segment.Trim())
            .Single(segment => segment.StartsWith($"{directiveName} ", StringComparison.Ordinal));

        return directive.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).ToArray();
    }
}
