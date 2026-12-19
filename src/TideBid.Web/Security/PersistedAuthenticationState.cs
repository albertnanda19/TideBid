namespace TideBid.Web.Security;

internal sealed record PersistedAuthenticationState(string? Name, IReadOnlyList<string> Roles);
