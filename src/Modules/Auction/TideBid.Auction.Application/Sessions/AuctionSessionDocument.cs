using System.Diagnostics.CodeAnalysis;

namespace TideBid.Auction.Application.Sessions;

public sealed class AuctionSessionDocument
{
    public Guid Id { get; set; }

    [SuppressMessage("Design", "CA1002:Do not expose generic lists", Justification = "Marten document persistence requires a settable list property.")]
    [SuppressMessage("Design", "CA2227:Collection properties should be read only", Justification = "Marten document persistence requires a settable list property.")]
    public List<AuctionSessionLotDocument> Lots { get; set; } = [];

    public int TickIntervalMilliseconds { get; set; }

    public string ComposedBy { get; set; } = string.Empty;

    public DateTimeOffset ComposedAtUtc { get; set; }

    public bool IsCancelled { get; set; }

    public string? CancelledBy { get; set; }

    public DateTimeOffset? CancelledAtUtc { get; set; }
}
