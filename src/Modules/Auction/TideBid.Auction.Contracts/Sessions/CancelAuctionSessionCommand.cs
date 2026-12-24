namespace TideBid.Auction.Contracts.Sessions;

public sealed record CancelAuctionSessionCommand(Guid AuctionSessionId, string? CancelledBy);
