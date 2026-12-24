namespace TideBid.Landing.Application.GetLotLabel;

public sealed record LotLabel(
    Guid LotId,
    string SpeciesCode,
    string SpeciesEnglishName,
    string SpeciesScientificName,
    string Grade,
    decimal WeightKg,
    DateTimeOffset LandedAtUtc,
    string VesselName,
    string VesselRegistrationNumber);
