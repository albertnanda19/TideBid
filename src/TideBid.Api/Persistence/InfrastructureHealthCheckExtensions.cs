using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using RabbitMQ.Client;

namespace TideBid.Api.Persistence;

internal static class InfrastructureHealthCheckExtensions
{
    public const string ReadinessTag = "ready";

    public static IServiceCollection AddInfrastructureHealthChecks(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        string rabbitMqConnectionString = InfrastructureConnectionNames.GetRequired(configuration, InfrastructureConnectionNames.RabbitMq);
        var rabbitMqUri = new Uri(rabbitMqConnectionString, UriKind.Absolute);

        services.AddSingleton(_ => CreateConnectionFactory(rabbitMqUri));

        var infrastructureOptions = configuration.GetSection(InfrastructureOptions.SectionName).Get<InfrastructureOptions>() ?? new InfrastructureOptions();
        var timeout = TimeSpan.FromSeconds(infrastructureOptions.HealthCheckTimeoutSeconds);

        services.AddHealthChecks()
            .AddCheck<PostgresqlHealthCheck>("postgresql", tags: [ReadinessTag], timeout: timeout)
            .AddCheck<RabbitMqHealthCheck>("rabbitmq", tags: [ReadinessTag], timeout: timeout)
            .AddCheck<ValkeyHealthCheck>("valkey", tags: [ReadinessTag], timeout: timeout);

        return services;
    }

    private static ConnectionFactory CreateConnectionFactory(Uri uri)
    {
        var factory = new ConnectionFactory
        {
            HostName = uri.Host,
            VirtualHost = string.IsNullOrEmpty(uri.AbsolutePath) || uri.AbsolutePath == "/" ? "/" : uri.AbsolutePath.TrimStart('/'),
            UserName = uri.UserInfo is { Length: > 0 } ? Uri.UnescapeDataString(uri.UserInfo.Split(':')[0]) : ConnectionFactory.DefaultUser,
            Password = uri.UserInfo is not null && uri.UserInfo.Contains(':', StringComparison.Ordinal)
                ? Uri.UnescapeDataString(uri.UserInfo[(uri.UserInfo.IndexOf(':', StringComparison.Ordinal) + 1)..])
                : ConnectionFactory.DefaultPass
        };
        if (uri.Port > 0)
        {
            factory.Port = uri.Port;
        }

        return factory;
    }
}
