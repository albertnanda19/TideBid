namespace TideBid.Auction.Domain.Sessions;

public readonly record struct AuctionSessionLotInput(
    Guid LotId,
    long ReservePricePerKgRupiah,
    long StartingPricePerKgRupiah,
    long PriceStepPerKgRupiah);
