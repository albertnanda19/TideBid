using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace TideBid.IntegrationTests.Landing;

[SuppressMessage("Performance", "CA1812:Internal classes that are apparently never instantiated", Justification = "Instantiated through dependency injection by the authentication scheme registration in LandingTestApiFactory.")]
internal sealed class LandingTestAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggerFactory, encoder)
{
    public const string SchemeName = "LandingTest";

    public const string HeaderName = "X-Landing-Test-Auth";

    private static readonly HashSet<string> _roles = new(StringComparer.Ordinal)
    {
        "fisher",
        "officer",
        "auctioneer",
        "buyer",
        "admin"
    };

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderName, out var values))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        string headerValue = values.ToString();
        int separatorIndex = headerValue.IndexOf(':', StringComparison.Ordinal);
        string role = separatorIndex < 0 ? headerValue : headerValue[..separatorIndex];
        if (!_roles.Contains(role))
        {
            return Task.FromResult(AuthenticateResult.Fail("Unknown landing test authentication role."));
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.Role, role)
        };
        if (separatorIndex >= 0)
        {
            claims.Add(new Claim("sub", headerValue[(separatorIndex + 1)..]));
        }

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
