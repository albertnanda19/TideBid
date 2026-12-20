using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using TideBid.Api.Idempotency;
using TideBid.Api.Persistence;
using TideBid.Api.Security;
using TideBid.IntegrationTests.Idempotency;

namespace TideBid.IntegrationTests.Api;

internal class TideBidApiFactory : WebApplicationFactory<Program>
{
    private readonly string _environment;
    private readonly bool _infrastructureEnabled;
    private readonly bool _configureConnectionStrings;
    private readonly InMemoryIdempotencyStore _idempotencyStore = new();

    public TideBidApiFactory()
        : this(Environments.Development)
    {
    }

    public TideBidApiFactory(string environment)
        : this(environment, infrastructureEnabled: false, configureConnectionStrings: false)
    {
    }

    public TideBidApiFactory(string environment, bool infrastructureEnabled, bool configureConnectionStrings)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(environment);
        _environment = environment;
        _infrastructureEnabled = infrastructureEnabled;
        _configureConnectionStrings = configureConnectionStrings;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.UseEnvironment(_environment);
        builder.UseSetting(KeycloakOptions.SectionName + ":Authority", "https://keycloak.test/realms/tidebid");
        builder.UseSetting(KeycloakOptions.SectionName + ":RequireHttpsMetadata", "false");
        builder.UseSetting(KeycloakOptions.SectionName + ":Audience", KeycloakOptions.DefaultAudience);
        builder.UseSetting(InfrastructureOptions.SectionName + ":Enabled", _infrastructureEnabled.ToString());
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IIdempotencyStore>();
            services.AddSingleton<IIdempotencyStore>(_idempotencyStore);
        });
        if (_configureConnectionStrings)
        {
            builder.UseSetting("ConnectionStrings:" + InfrastructureConnectionNames.Postgres, "Host=localhost;Database=tidebid;Username=test;Password=test");
            builder.UseSetting("ConnectionStrings:" + InfrastructureConnectionNames.RabbitMq, "amqp://guest:guest@localhost:5672/");
            builder.UseSetting("ConnectionStrings:" + InfrastructureConnectionNames.Valkey, "localhost:6379,password=test,abortConnect=false");
        }
    }
}
