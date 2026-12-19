namespace TideBid.Web.Security;

internal sealed class KeycloakOptions
{
    public const string SectionName = "Keycloak";

    public const string DefaultClientId = "tidebid-web";

    public string Authority { get; set; } = string.Empty;

    public string ClientId { get; set; } = DefaultClientId;

    public bool RequireHttpsMetadata { get; set; } = true;
}
