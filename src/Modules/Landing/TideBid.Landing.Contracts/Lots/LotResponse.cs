namespace TideBid.Landing.Contracts.Lots;

public sealed record LotResponse(
    Guid LotId,
    Guid LandingId,
    string SpeciesCode,
    string SpeciesEnglishName,
    string SpeciesScientificName,
    string Grade,
    decimal WeightKg,
    long ReservePricePerKgRupiah,
    long Version,
    DateTimeOffset CreatedAtUtc);
