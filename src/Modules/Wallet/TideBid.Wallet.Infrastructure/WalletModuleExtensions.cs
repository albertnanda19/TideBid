using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TideBid.Wallet.Infrastructure;

public static class WalletModuleExtensions
{
    public static IServiceCollection AddWalletModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        return services;
    }
}
