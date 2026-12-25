namespace TideBid.Landing.Application.Lots;

public sealed record LotListRow(
    Guid LotId,
    Guid LandingId,
    string SpeciesCode,
    string Grade,
    decimal WeightKg,
    long ReservePricePerKgRupiah,
    long Version,
    DateTimeOffset CreatedAtUtc,
    string Status,
    string VesselName,
    string CatchZoneCode,
    DateTimeOffset LandedAtUtc);
