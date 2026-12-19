using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;

namespace TideBid.Api.Security;

internal sealed class KeycloakRolesClaimsTransformation : IClaimsTransformation
{
    private const string RealmAccessClaimType = "realm_access";

    private const string RolesPropertyName = "roles";

    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        if (principal.Identity is not ClaimsIdentity identity)
        {
            return Task.FromResult(principal);
        }

        string? realmAccess = principal.FindFirst(RealmAccessClaimType)?.Value;
        if (string.IsNullOrWhiteSpace(realmAccess))
        {
            return Task.FromResult(principal);
        }

        JsonDocument parsedDocument;
        try
        {
            parsedDocument = JsonDocument.Parse(realmAccess);
        } catch (JsonException)
        {
            return Task.FromResult(principal);
        }

        using (parsedDocument)
        {
            if (!parsedDocument.RootElement.TryGetProperty(RolesPropertyName, out var roles) || roles.ValueKind != JsonValueKind.Array)
            {
                return Task.FromResult(principal);
            }

            var existingRoles = identity.FindAll(ClaimTypes.Role).Select(claim => claim.Value).ToHashSet(StringComparer.Ordinal);
            foreach (var roleElement in roles.EnumerateArray())
            {
                string? role = roleElement.GetString();
                if (!string.IsNullOrWhiteSpace(role) && existingRoles.Add(role))
                {
                    identity.AddClaim(new Claim(ClaimTypes.Role, role));
                }
            }
        }

        return Task.FromResult(principal);
    }
}
