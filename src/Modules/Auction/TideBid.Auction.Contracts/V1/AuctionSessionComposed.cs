using TideBid.BuildingBlocks.Contracts.Events;

namespace TideBid.Auction.Contracts.V1;

public sealed record AuctionSessionComposed(Guid AuctionSessionId, IReadOnlyList<Guid> LotIds) : IntegrationEvent;
