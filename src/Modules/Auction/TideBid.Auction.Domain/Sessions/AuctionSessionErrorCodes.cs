namespace TideBid.Auction.Domain.Sessions;

public static class AuctionSessionErrorCodes
{
    public const string IdRequired = "AuctionSession.IdRequired";

    public const string ComposedByRequired = "AuctionSession.ComposedByRequired";

    public const string CancelledByRequired = "AuctionSession.CancelledByRequired";

    public const string LotsRequired = "AuctionSession.LotsRequired";

    public const string TooManyLots = "AuctionSession.TooManyLots";

    public const string LotIdRequired = "AuctionSession.LotIdRequired";

    public const string DuplicateLotId = "AuctionSession.DuplicateLotId";

    public const string ReservePriceNotPositive = "AuctionSession.ReservePriceNotPositive";

    public const string StartingPriceNotAboveReservePrice = "AuctionSession.StartingPriceNotAboveReservePrice";

    public const string StartingPriceTooLarge = "AuctionSession.StartingPriceTooLarge";

    public const string PriceStepNotPositive = "AuctionSession.PriceStepNotPositive";

    public const string PriceStepTooLarge = "AuctionSession.PriceStepTooLarge";

    public const string TickIntervalTooSmall = "AuctionSession.TickIntervalTooSmall";

    public const string TickIntervalTooLarge = "AuctionSession.TickIntervalTooLarge";

    public const string AlreadyCancelled = "AuctionSession.AlreadyCancelled";

    public const string NotFound = "AuctionSession.NotFound";

    public const string LotNotFound = "AuctionSession.LotNotFound";

    public const string LotAlreadyInActiveSession = "AuctionSession.LotAlreadyInActiveSession";
}
