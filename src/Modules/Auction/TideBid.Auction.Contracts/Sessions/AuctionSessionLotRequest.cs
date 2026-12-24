namespace TideBid.Auction.Contracts.Sessions;

public sealed record AuctionSessionLotRequest(
    Guid LotId,
    long ReservePricePerKgRupiah,
    long StartingPricePerKgRupiah,
    long PriceStepPerKgRupiah);
