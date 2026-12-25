using TideBid.Auction.Contracts.Sessions;

namespace TideBid.Api.Endpoints.Auction;

internal static class AuctionSessionETag
{
    public static string Format(AuctionSessionResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return response.IsCancelled ? "\"2\"" : "\"1\"";
    }
}
