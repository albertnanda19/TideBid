using FluentValidation.Results;
using TideBid.Landing.Domain.Landings;

namespace TideBid.Landing.Application.Landings;

internal static class LandingDeclarationValidation
{
    public static IReadOnlyList<ValidationFailure> Validate(
        string? vesselName,
        string? vesselRegistrationNumber,
        string? skipperName,
        string? catchZoneCode,
        string? landedAtRaw,
        DateTimeOffset nowUtc,
        string? actorIdentity,
        string actorRequiredCode,
        string actorMessage,
        string actorPropertyName)
    {
        var failures = new List<ValidationFailure>();
        var declaration = LandingDeclaration.TryCreate(
            vesselName,
            vesselRegistrationNumber,
            skipperName,
            catchZoneCode,
            landedAtRaw,
            nowUtc);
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

        if (string.IsNullOrWhiteSpace(actorIdentity))
        {
            failures.Add(new ValidationFailure(actorPropertyName, actorMessage)
            {
                ErrorCode = actorRequiredCode,
            });
        }

        return failures;
    }

    private static string PropertyNameFor(string code)
    {
        return code switch
        {
            LandingErrorCodes.VesselNameRequired or LandingErrorCodes.VesselNameTooLong or LandingErrorCodes.VesselNameInvalidCharacters => "VesselName",
            LandingErrorCodes.VesselRegistrationNumberRequired or LandingErrorCodes.VesselRegistrationNumberTooLong or LandingErrorCodes.VesselRegistrationNumberInvalidCharacters => "VesselRegistrationNumber",
            LandingErrorCodes.SkipperNameRequired or LandingErrorCodes.SkipperNameTooLong or LandingErrorCodes.SkipperNameInvalidCharacters => "SkipperName",
            LandingErrorCodes.CatchZoneUnsupported => "CatchZoneCode",
            LandingErrorCodes.LandedAtRequired or LandingErrorCodes.LandedAtInvalidFormat or LandingErrorCodes.LandedAtMissingOffset or LandingErrorCodes.LandedAtInFuture => "LandedAt",
            _ => string.Empty,
        };
    }
}
