using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TideBid.Api.Realtime;
using TideBid.Api.Security;

namespace TideBid.IntegrationTests.Idempotency;

[SuppressMessage("Performance", "CA1812:Internal classes that are apparently never instantiated", Justification = "Instantiated through dependency injection by the authentication scheme registration in IdempotencyTestHost.")]
internal sealed class IdempotencyTestAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggerFactory, encoder)
{
    public const string SchemeName = "IdempotencyTest";

    public const string HeaderName = "X-Idempotency-Test-Auth";

    public const string BuyerA = "buyer-a";

    public const string BuyerB = "buyer-b";

    public const string FisherA = "fisher-a";

    public const string BuyerWithoutSubject = "buyer-no-subject";

    private const string TestNameClaimType = "test-name";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderName, out var values))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        Claim[]? claims = values.ToString() switch
        {
            BuyerA => [new Claim(HubUserIdentity.SubjectClaimType, "user-a"), new Claim(ClaimTypes.Role, ApiRoles.Buyer)],
            BuyerB => [new Claim(HubUserIdentity.SubjectClaimType, "user-b"), new Claim(ClaimTypes.Role, ApiRoles.Buyer)],
            FisherA => [new Claim(HubUserIdentity.SubjectClaimType, "user-a"), new Claim(ClaimTypes.Role, ApiRoles.Fisher)],
            BuyerWithoutSubject => [new Claim(TestNameClaimType, "user-a"), new Claim(ClaimTypes.Role, ApiRoles.Buyer)],
            _ => null
        };
        if (claims is null)
        {
            return Task.FromResult(AuthenticateResult.Fail("Unknown idempotency test authentication mode."));
        }

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
