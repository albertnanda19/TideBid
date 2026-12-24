using TideBid.BuildingBlocks.Contracts.Events;

namespace TideBid.Auction.Contracts.V1;

public sealed record AuctionSessionCancelled(Guid AuctionSessionId, IReadOnlyList<Guid> LotIds) : IntegrationEvent;
