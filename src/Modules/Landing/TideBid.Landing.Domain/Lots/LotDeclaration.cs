using TideBid.BuildingBlocks.Money;
using TideBid.BuildingBlocks.Results;

namespace TideBid.Landing.Domain.Lots;

public readonly record struct LotDeclaration(Species Species, LotGrade Grade, Weight Weight, Money ReservePricePerKg)
{
    public const long MaxReservePricePerKgRupiah = 10000000L;

    public static Result<LotDeclaration> TryCreate(
        string? speciesCode,
        string? grade,
        decimal weightKg,
        long reservePricePerKgRupiah)
    {
        var errors = new List<Error>();
        var species = Species.TryCreate(speciesCode);
        if (species.IsFailure)
        {
            errors.AddRange(species.Errors);
        }

        var lotGrade = LotGrade.TryCreate(grade);
        if (lotGrade.IsFailure)
        {
            errors.AddRange(lotGrade.Errors);
        }

        var weight = Weight.TryCreate(weightKg);
        if (weight.IsFailure)
        {
            errors.AddRange(weight.Errors);
        }

        Money reservePrice = default;
        if (reservePricePerKgRupiah <= 0L)
        {
            errors.Add(Error.Validation(
                LotErrorCodes.ReservePriceNotPositive,
                "Reserve price per kilogram must be greater than zero rupiah."));
        } else if (reservePricePerKgRupiah > MaxReservePricePerKgRupiah)
        {
            errors.Add(Error.Validation(
                LotErrorCodes.ReservePriceTooLarge,
                "Reserve price per kilogram must not exceed 10000000 rupiah."));
        } else
        {
            reservePrice = Money.FromRupiah(reservePricePerKgRupiah);
        }

        if (errors.Count > 0)
        {
            return Result<LotDeclaration>.Failure(errors);
        }

        return Result<LotDeclaration>.Success(new LotDeclaration(
            species.Value,
            lotGrade.Value,
            weight.Value,
            reservePrice));
    }
}
