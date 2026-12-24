using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TideBid.Auction.Infrastructure;

public static class AuctionModuleExtensions
{
    public static IServiceCollection AddAuctionModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        return services;
    }
}
