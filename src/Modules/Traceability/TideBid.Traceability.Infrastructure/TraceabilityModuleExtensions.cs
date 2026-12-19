using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TideBid.Traceability.Infrastructure;

public static class TraceabilityModuleExtensions
{
    public static IServiceCollection AddTraceabilityModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        return services;
    }
}
