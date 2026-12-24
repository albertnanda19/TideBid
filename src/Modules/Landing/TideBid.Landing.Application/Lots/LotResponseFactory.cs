using TideBid.Landing.Contracts.Lots;
using TideBid.Landing.Domain.Lots;

namespace TideBid.Landing.Application.Lots;

public static class LotResponseFactory
{
    public static LotResponse FromLot(Lot lot)
    {
        ArgumentNullException.ThrowIfNull(lot);
        return new LotResponse(
            lot.Id.Value,
            lot.LandingId.Value,
            lot.Species.Code,
            lot.Species.EnglishName,
            lot.Species.ScientificName,
            lot.Grade!.Value.ToString(),
            lot.Weight.Kilograms,
            lot.ReservePricePerKg.AmountRupiah,
            lot.Version,
            lot.CreatedAtUtc);
    }
}
