using FluentValidation.Results;
using TideBid.Landing.Contracts.Lots;
using TideBid.Landing.Domain.Lots;

namespace TideBid.Landing.Application.Lots;

internal static class LotValidation
{
    public static IReadOnlyList<ValidationFailure> Validate(CreateLotCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var failures = new List<ValidationFailure>();
        if (command.LandingId == Guid.Empty)
        {
            failures.Add(new ValidationFailure("LandingId", "Landing id is required.")
            {
                ErrorCode = LotErrorCodes.LandingIdRequired,
            });
        }

        var declaration = LotDeclaration.TryCreate(
            command.SpeciesCode,
            command.Grade,
            command.WeightKg,
            command.ReservePricePerKgRupiah);
        if (declaration.IsFailure)
        {
            foreach (var error in declaration.Errors)
            {
                failures.Add(new ValidationFailure(PropertyNameFor(error.Code), error.Message)
                {
                    ErrorCode = error.Code,
                });
            }
        }

        if (string.IsNullOrWhiteSpace(command.CreatedBy))
        {
            failures.Add(new ValidationFailure("CreatedBy", "Creator identity is required.")
            {
                ErrorCode = LotErrorCodes.CreatedByRequired,
            });
        }

        return failures;
    }

    private static string PropertyNameFor(string code)
    {
        return code switch
        {
            LotErrorCodes.SpeciesRequired or LotErrorCodes.SpeciesUnsupported => "SpeciesCode",
            LotErrorCodes.GradeRequired or LotErrorCodes.GradeUnsupported => "Grade",
            LotErrorCodes.WeightNotPositive or LotErrorCodes.WeightTooLarge or LotErrorCodes.WeightInvalidScale => "WeightKg",
            LotErrorCodes.ReservePriceNotPositive or LotErrorCodes.ReservePriceTooLarge => "ReservePricePerKgRupiah",
            _ => string.Empty,
        };
    }
}
