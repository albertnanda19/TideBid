namespace TideBid.Landing.Infrastructure.Projections;

public sealed class LandingSummary
{
    public Guid Id { get; set; }

    public string VesselName { get; set; } = string.Empty;

    public string CatchZoneCode { get; set; } = string.Empty;

    public DateTimeOffset LandedAtUtc { get; set; }
}
