namespace TideBid.Auction.Contracts.Sessions;

public sealed record AuctionSessionLotRequest(
    Guid LotId,
    long StartingPricePerKgRupiah,
    long PriceStepPerKgRupiah);
