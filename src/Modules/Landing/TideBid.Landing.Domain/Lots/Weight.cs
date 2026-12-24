using TideBid.BuildingBlocks.Results;

namespace TideBid.Landing.Domain.Lots;

public readonly record struct Weight
{
    public const decimal MaxKilograms = 10000m;

    private Weight(decimal kilograms)
    {
        Kilograms = kilograms;
    }

    public decimal Kilograms { get; }

    public static Result<Weight> TryCreate(decimal kilograms)
    {
        if (kilograms <= 0m)
        {
            return Result<Weight>.Failure(Error.Validation(
                LotErrorCodes.WeightNotPositive,
                "Weight must be greater than zero kilograms."));
        }

        if (kilograms > MaxKilograms)
        {
            return Result<Weight>.Failure(Error.Validation(
                LotErrorCodes.WeightTooLarge,
                "Weight must not exceed 10000 kilograms."));
        }

        if (decimal.Round(kilograms, 2) != kilograms)
        {
            return Result<Weight>.Failure(Error.Validation(
                LotErrorCodes.WeightInvalidScale,
                "Weight must have at most two decimal places."));
        }

        return Result<Weight>.Success(new Weight(kilograms));
    }

    internal static Weight FromValidated(decimal kilograms)
    {
        var result = TryCreate(kilograms);
        if (result.IsFailure)
        {
            throw new InvalidOperationException("Stored lot weight is outside the supported range.");
        }

        return result.Value;
    }

    public override string ToString() => Kilograms.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
