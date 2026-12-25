namespace TideBid.Landing.Application.LotScheduling;

public sealed class ProcessedAuctionSessionEvent
{
    public Guid Id { get; set; }

    public Guid AuctionSessionId { get; set; }

    public DateTimeOffset OccurredAtUtc { get; set; }
}
