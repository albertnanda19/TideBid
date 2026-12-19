using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TideBid.Landing.Infrastructure;

public static class LandingModuleExtensions
{
    public static IServiceCollection AddLandingModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        return services;
    }
}
