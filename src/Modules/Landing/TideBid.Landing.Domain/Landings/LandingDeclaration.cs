using TideBid.BuildingBlocks.Results;

namespace TideBid.Landing.Domain.Landings;

public readonly record struct LandingDeclaration(Vessel Vessel, Skipper Skipper, CatchZone CatchZone, LandedAt LandedAt)
{
    public static Result<LandingDeclaration> TryCreate(
        string? vesselName,
        string? vesselRegistrationNumber,
        string? skipperName,
        string? catchZoneCode,
        string? landedAtRaw,
        DateTimeOffset nowUtc)
    {
        var errors = new List<Error>();
        var vessel = Vessel.TryCreate(vesselName, vesselRegistrationNumber);
        if (vessel.IsFailure)
        {
            errors.AddRange(vessel.Errors);
        }

        var skipper = Skipper.TryCreate(skipperName);
        if (skipper.IsFailure)
        {
            errors.AddRange(skipper.Errors);
        }

        var catchZone = CatchZone.TryCreate(catchZoneCode);
        if (catchZone.IsFailure)
        {
            errors.AddRange(catchZone.Errors);
        }

        var landedAt = LandedAt.TryCreate(landedAtRaw, nowUtc);
        if (landedAt.IsFailure)
        {
            errors.AddRange(landedAt.Errors);
        }

        if (errors.Count > 0)
        {
            return Result<LandingDeclaration>.Failure(errors);
        }

        return Result<LandingDeclaration>.Success(new LandingDeclaration(
            vessel.Value,
            skipper.Value,
            catchZone.Value,
            landedAt.Value));
    }
}
