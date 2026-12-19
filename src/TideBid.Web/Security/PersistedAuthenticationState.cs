using System.Security.Claims;

namespace TideBid.Web.Security;

internal sealed record PersistedAuthenticationState(string? Name, IReadOnlyList<string> Roles)
{
    internal const string StateKey = "TideBidAuthState";

    internal static PersistedAuthenticationState? FromPrincipal(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        if (principal.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        string[] roles = principal.FindAll(ClaimTypes.Role).Select(claim => claim.Value).ToArray();
        return new PersistedAuthenticationState(principal.Identity.Name, roles);
    }
}
