using TideBid.Auction.Contracts.Sessions;

namespace TideBid.Api.Endpoints.Auction;

internal sealed record AuctionSessionRequest(
    IReadOnlyList<AuctionSessionLotRequest>? Lots,
    int TickIntervalMilliseconds);
