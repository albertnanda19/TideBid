namespace TideBid.Auction.Contracts.Sessions;

public sealed record AuctionSessionLotResponse(
    Guid LotId,
    long ReservePricePerKgRupiah,
    long StartingPricePerKgRupiah,
    long PriceStepPerKgRupiah);
