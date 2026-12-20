using System.Security.Claims;

namespace TideBid.Api.Realtime;

internal static class HubUserIdentity
{
    public const string SubjectClaimType = "sub";

    public static bool TryGetSubject(ClaimsPrincipal? principal, out string subject)
    {
        string? value = principal?.FindFirstValue(SubjectClaimType);
        if (!string.IsNullOrWhiteSpace(value))
        {
            subject = value;
            return true;
        }

        subject = string.Empty;
        return false;
    }
}
