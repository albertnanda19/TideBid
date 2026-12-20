namespace TideBid.Landing.Contracts.Landings;

public sealed record CorrectLandingCommand(
    Guid LandingId,
    string? VesselName,
    string? VesselRegistrationNumber,
    string? SkipperName,
    string? CatchZoneCode,
    string? LandedAt,
    string? CorrectedBy,
    long ExpectedVersion);
