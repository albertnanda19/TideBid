using TideBid.Auction.Contracts.Sessions;

namespace TideBid.Api.Endpoints.Auction;

internal sealed record AuctionSessionRepresentation(
    Guid AuctionSessionId,
    IReadOnlyList<AuctionSessionLotResponse> Lots,
    int TickIntervalMilliseconds,
    string ComposedBy,
    DateTimeOffset ComposedAtUtc,
    bool IsCancelled,
    string? CancelledBy,
    DateTimeOffset? CancelledAtUtc)
{
    public static AuctionSessionRepresentation FromResponse(AuctionSessionResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return new AuctionSessionRepresentation(
            response.AuctionSessionId,
            response.Lots,
            response.TickIntervalMilliseconds,
            response.ComposedBy,
            response.ComposedAtUtc,
            response.IsCancelled,
            response.CancelledBy,
            response.CancelledAtUtc);
    }
}
