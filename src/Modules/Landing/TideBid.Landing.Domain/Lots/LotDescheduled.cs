using TideBid.BuildingBlocks.Domain;

namespace TideBid.Landing.Domain.Lots;

public sealed record LotDescheduled(
    LotId LotId,
    Guid AuctionSessionId,
    DateTimeOffset DescheduledAtUtc) : IDomainEvent;
