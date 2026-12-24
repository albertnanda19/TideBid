using TideBid.Landing.Contracts.Lots;

namespace TideBid.Api.Endpoints.Landing;

internal sealed record LotRepresentation(
    Guid LotId,
    Guid LandingId,
    string SpeciesCode,
    string SpeciesEnglishName,
    string SpeciesScientificName,
    string Grade,
    decimal WeightKg,
    long ReservePricePerKgRupiah,
    long Version,
    DateTimeOffset CreatedAtUtc)
{
    public static LotRepresentation FromLot(LotResponse lot)
    {
        ArgumentNullException.ThrowIfNull(lot);
        return new LotRepresentation(
            lot.LotId,
            lot.LandingId,
            lot.SpeciesCode,
            lot.SpeciesEnglishName,
            lot.SpeciesScientificName,
            lot.Grade,
            lot.WeightKg,
            lot.ReservePricePerKgRupiah,
            lot.Version,
            lot.CreatedAtUtc);
    }
}
