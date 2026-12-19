using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TideBid.Settlement.Infrastructure;

public static class SettlementModuleExtensions
{
    public static IServiceCollection AddSettlementModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        return services;
    }
}
