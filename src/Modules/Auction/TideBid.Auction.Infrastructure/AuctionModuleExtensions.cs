using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TideBid.Auction.Application.Sessions;

namespace TideBid.Auction.Infrastructure;

public static class AuctionModuleExtensions
{
    public const string DefaultSchemaName = "auction";

    public const string SchemaNameConfigurationKey = "Auction:SchemaName";

    public static IServiceCollection AddAuctionModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        string? schemaName = configuration[SchemaNameConfigurationKey];
        if (string.IsNullOrWhiteSpace(schemaName))
        {
            schemaName = DefaultSchemaName;
        }

        string resolvedSchemaName = schemaName.Trim();
        services.ConfigureMarten(options =>
        {
            var sessionSchema = options.Schema.For<AuctionSessionDocument>();
            sessionSchema.DatabaseSchemaName(resolvedSchemaName);
            sessionSchema.UseOptimisticConcurrency(true);
            options.Schema.For<AuctionLotLockDocument>().DatabaseSchemaName(resolvedSchemaName);
        });
        services.TryAddSingleton(TimeProvider.System);
        return services;
    }
}
