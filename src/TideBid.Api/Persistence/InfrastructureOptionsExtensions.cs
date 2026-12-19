using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TideBid.Api.Persistence;

internal static class InfrastructureOptionsExtensions
{
    public static IServiceCollection AddInfrastructureOptions(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        bool anyConnectionStringConfigured =
            !string.IsNullOrWhiteSpace(configuration.GetConnectionString(InfrastructureConnectionNames.Postgres))
            || !string.IsNullOrWhiteSpace(configuration.GetConnectionString(InfrastructureConnectionNames.RabbitMq))
            || !string.IsNullOrWhiteSpace(configuration.GetConnectionString(InfrastructureConnectionNames.Valkey));

        services.AddOptions<InfrastructureOptions>()
            .BindConfiguration(InfrastructureOptions.SectionName)
            .Validate(
                options => options.Enabled || !anyConnectionStringConfigured,
                "Infrastructure:Enabled cannot be false when infrastructure connection strings are configured.")
            .Validate(
                options => options.HealthCheckTimeoutSeconds is >= 1 and <= 30,
                "Infrastructure:HealthCheckTimeoutSeconds must be between 1 and 30.")
            .ValidateOnStart();

        return services;
    }
}
