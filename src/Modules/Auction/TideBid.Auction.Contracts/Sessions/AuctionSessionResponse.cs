namespace TideBid.Auction.Contracts.Sessions;

public sealed record AuctionSessionResponse(
    Guid AuctionSessionId,
    IReadOnlyList<AuctionSessionLotResponse> Lots,
    int TickIntervalMilliseconds,
    string ComposedBy,
    DateTimeOffset ComposedAtUtc,
    bool IsCancelled,
    string? CancelledBy,
    DateTimeOffset? CancelledAtUtc);
