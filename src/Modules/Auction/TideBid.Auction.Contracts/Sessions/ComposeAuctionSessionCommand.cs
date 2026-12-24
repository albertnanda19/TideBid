namespace TideBid.Auction.Contracts.Sessions;

public sealed record ComposeAuctionSessionCommand(
    IReadOnlyList<AuctionSessionLotRequest> Lots,
    int TickIntervalMilliseconds,
    string? ComposedBy);
