using TideBid.Auction.Application.Sessions;
using Wolverine;

namespace TideBid.Auction.Infrastructure;

public sealed class AuctionWolverineExtension : IWolverineExtension
{
    public void Configure(WolverineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Discovery.IncludeAssembly(typeof(AuctionSessionDocument).Assembly);
    }
}
