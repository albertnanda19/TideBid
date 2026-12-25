namespace TideBid.Auction.Application.Sessions;

public sealed class AuctionSessionLotDocument
{
    public Guid LotId { get; set; }

    public long ReservePricePerKgRupiah { get; set; }

    public long StartingPricePerKgRupiah { get; set; }

    public long PriceStepPerKgRupiah { get; set; }
}
