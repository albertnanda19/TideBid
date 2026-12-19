using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Wolverine.Marten;

namespace TideBid.Api.Persistence;

internal static class MartenPersistenceExtensions
{
    public static IServiceCollection AddApiPersistence(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        string connectionString = InfrastructureConnectionNames.GetRequired(configuration, InfrastructureConnectionNames.Postgres);

        services.AddOptions<MartenOptions>()
            .BindConfiguration(MartenOptions.SectionName)
            .Validate(options => !string.IsNullOrWhiteSpace(options.EventsSchemaName), "Marten:EventsSchemaName is required.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.WolverineSchemaName), "Marten:WolverineSchemaName is required.")
            .Validate(
                options => !string.Equals(options.EventsSchemaName, options.WolverineSchemaName, StringComparison.Ordinal),
                "Marten:EventsSchemaName and Marten:WolverineSchemaName must be different schemas.")
            .ValidateOnStart();

        var martenOptions = configuration.GetSection(MartenOptions.SectionName).Get<MartenOptions>() ?? new MartenOptions();

        var marten = services.AddMarten(options =>
            {
                options.Events.DatabaseSchemaName = martenOptions.EventsSchemaName;
            })
            .IntegrateWithWolverine(integration =>
            {
                integration.MainDatabaseConnectionString = connectionString;
                integration.MessageStorageSchemaName = martenOptions.WolverineSchemaName;
            });

        marten.UseNpgsqlDataSource();
        marten.UseLightweightSessions();

        if (environment.IsDevelopment())
        {
            marten.ApplyAllDatabaseChangesOnStartup();
        }

        return services;
    }
}
