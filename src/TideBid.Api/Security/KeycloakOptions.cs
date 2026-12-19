namespace TideBid.Api.Security;

internal sealed class KeycloakOptions
{
    public const string SectionName = "Keycloak";

    public const string DefaultAudience = "tidebid-api";

    public string Authority { get; set; } = string.Empty;

    public bool RequireHttpsMetadata { get; set; } = true;

    public string Audience { get; set; } = DefaultAudience;
}
