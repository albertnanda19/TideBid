using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;
using TideBid.Api.Security;

namespace TideBid.IntegrationTests.Api;

internal sealed class TideBidApiFactory : WebApplicationFactory<Program>
{
    private readonly string _environment;

    public TideBidApiFactory()
        : this(Environments.Development)
    {
    }

    public TideBidApiFactory(string environment)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(environment);
        _environment = environment;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.UseEnvironment(_environment);
        builder.UseSetting(KeycloakOptions.SectionName + ":Authority", "https://keycloak.test/realms/tidebid");
        builder.UseSetting(KeycloakOptions.SectionName + ":RequireHttpsMetadata", "false");
        builder.UseSetting(KeycloakOptions.SectionName + ":Audience", KeycloakOptions.DefaultAudience);
    }
}
