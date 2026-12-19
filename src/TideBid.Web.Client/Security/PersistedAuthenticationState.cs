using System.Security.Claims;

namespace TideBid.Web.Client.Security;

internal sealed record PersistedAuthenticationState(string? Name, IReadOnlyList<string>? Roles)
{
    internal const string StateKey = "TideBidAuthState";

    private const string AuthenticationType = "PersistedAuthentication";

    internal ClaimsPrincipal ToPrincipal()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            return new ClaimsPrincipal(new ClaimsIdentity());
        }

        var claims = new List<Claim> { new Claim(ClaimTypes.Name, Name) };
        if (Roles is not null)
        {
            var addedRoles = new HashSet<string>(StringComparer.Ordinal);
            foreach (string role in Roles)
            {
                if (!string.IsNullOrWhiteSpace(role) && addedRoles.Add(role))
                {
                    claims.Add(new Claim(ClaimTypes.Role, role));
                }
            }
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, AuthenticationType));
    }
}
