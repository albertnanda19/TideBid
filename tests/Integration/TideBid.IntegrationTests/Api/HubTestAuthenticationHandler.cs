using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TideBid.Api.Realtime;

namespace TideBid.IntegrationTests.Api;

[SuppressMessage("Performance", "CA1812:Internal classes that are apparently never instantiated", Justification = "Instantiated through dependency injection by the authentication scheme registration in HubTestApiFactory.")]
internal sealed class HubTestAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggerFactory, encoder)
{
    public const string SchemeName = "HubTest";

    public const string HeaderName = "X-Hub-Test-Auth";

    public const string WithSubject = "with-subject";

    public const string WithoutSubject = "without-subject";

    public const string WhitespaceSubject = "whitespace-subject";

    private const string TestNameClaimType = "test-name";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderName, out var values))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        Claim[]? claims = values.ToString() switch
        {
            WithSubject => [new Claim(HubUserIdentity.SubjectClaimType, "user-1")],
            WithoutSubject => [new Claim(TestNameClaimType, "user-1")],
            WhitespaceSubject => [new Claim(HubUserIdentity.SubjectClaimType, "   ")],
            _ => null
        };
        if (claims is null)
        {
            return Task.FromResult(AuthenticateResult.Fail("Unknown hub test authentication mode."));
        }

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
