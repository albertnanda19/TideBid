using Microsoft.Extensions.Configuration;

namespace TideBid.Api.Persistence;

internal static class InfrastructureConnectionNames
{
    public const string Postgres = "tidebid";

    public const string RabbitMq = "rabbitmq";

    public const string Valkey = "valkey";

    public static string GetRequired(IConfiguration configuration, string connectionName)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionName);

        string? connectionString = configuration.GetConnectionString(connectionName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string '{connectionName}' is required when infrastructure is enabled. Configure ConnectionStrings__{connectionName} (Aspire supplies it).");
        }

        return connectionString;
    }
}
