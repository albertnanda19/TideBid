using TideBid.BuildingBlocks.Domain;

namespace TideBid.Landing.Domain.Lots;

public sealed record LotScheduled(
    LotId LotId,
    Guid AuctionSessionId,
    DateTimeOffset ScheduledAtUtc) : IDomainEvent;
