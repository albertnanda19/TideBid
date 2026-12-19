using Microsoft.Extensions.Options;

namespace TideBid.Web.Security;

internal sealed class KeycloakOptionsValidator : IValidateOptions<KeycloakOptions>
{
    public ValidateOptionsResult Validate(string? name, KeycloakOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();
        if (!Uri.TryCreate(options.Authority, UriKind.Absolute, out _))
        {
            failures.Add("Keycloak:Authority must be an absolute URI. Set the Keycloak__Authority environment variable.");
        }

        if (string.IsNullOrWhiteSpace(options.ClientId))
        {
            failures.Add("Keycloak:ClientId is required.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
