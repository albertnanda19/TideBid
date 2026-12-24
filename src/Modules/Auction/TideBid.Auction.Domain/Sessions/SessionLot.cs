using TideBid.BuildingBlocks.Money;

namespace TideBid.Auction.Domain.Sessions;

public sealed record SessionLot(
    Guid LotId,
    Money ReservePricePerKg,
    Money StartingPricePerKg,
    Money PriceStepPerKg);
