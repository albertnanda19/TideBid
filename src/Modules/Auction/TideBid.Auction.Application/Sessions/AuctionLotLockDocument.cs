namespace TideBid.Auction.Application.Sessions;

public sealed class AuctionLotLockDocument
{
    public Guid Id { get; set; }

    public Guid AuctionSessionId { get; set; }
}
