namespace TideBid.Landing.Infrastructure.Projections;

public sealed class LotListItem
{
    public Guid Id { get; set; }

    public Guid LandingId { get; set; }

    public string SpeciesCode { get; set; } = string.Empty;

    public string Grade { get; set; } = string.Empty;

    public decimal WeightKg { get; set; }

    public long ReservePricePerKgRupiah { get; set; }

    public long Version { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public string Status { get; set; } = string.Empty;

    public Guid? AuctionSessionId { get; set; }
}
