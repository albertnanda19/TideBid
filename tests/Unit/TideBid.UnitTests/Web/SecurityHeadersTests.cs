using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TideBid.Web.Security;

namespace TideBid.UnitTests.Web;

[Trait("Category", "Web")]
public sealed class SecurityHeadersTests
{
    [Fact]
    public void CreateContentSecurityPolicy_WithNonce_ContainsNonceTokenInScriptSrc()
    {
        string policy = SecurityHeadersExtensions.CreateContentSecurityPolicy("test-nonce-value");

        GetScriptSrcTokens(policy).ShouldContain("'nonce-test-nonce-value'");
    }

    [Fact]
    public void CreateContentSecurityPolicy_WithAnyNonce_HasNoUnsafeInlineOrEvalTokenInScriptSrc()
    {
        string policy = SecurityHeadersExtensions.CreateContentSecurityPolicy(SecurityHeadersExtensions.CreateNonce());

        string[] tokens = GetScriptSrcTokens(policy);

        tokens.ShouldNotContain("'unsafe-inline'");
        tokens.ShouldNotContain("'unsafe-eval'");
        tokens.ShouldContain("'wasm-unsafe-eval'");
        tokens.ShouldContain("'self'");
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
        var services = new ServiceCollection().BuildServiceProvider();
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
    }

    private static string[] GetScriptSrcTokens(string policy)
    {
        string scriptSrc = policy
            .Split(';')
            .Select(segment => segment.Trim())
            .Single(segment => segment.StartsWith("script-src ", StringComparison.Ordinal));

        return scriptSrc.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }
}
