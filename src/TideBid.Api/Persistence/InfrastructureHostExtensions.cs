using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TideBid.Api.Caching;
using TideBid.Api.Messaging;

namespace TideBid.Api.Persistence;

internal static class InfrastructureHostExtensions
{
    public static bool AddApiInfrastructure(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddInfrastructureOptions(builder.Configuration);

        var options = builder.Configuration.GetSection(InfrastructureOptions.SectionName).Get<InfrastructureOptions>() ?? new InfrastructureOptions();
        if (!options.Enabled)
        {
            return false;
        }

        builder.AddNpgsqlDataSource(
            InfrastructureConnectionNames.Postgres,
            settings => settings.DisableHealthChecks = true);

        builder.Services.AddApiPersistence(builder.Configuration, builder.Environment);
        builder.AddApiMessaging(builder.Configuration);
        builder.Services.AddApiCaching(builder.Configuration);
        builder.Services.AddInfrastructureHealthChecks(builder.Configuration);

        return true;
    }
}
