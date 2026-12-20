namespace TideBid.Landing.Contracts.Landings;

public sealed record RecordLandingCommand(
    string? VesselName,
    string? VesselRegistrationNumber,
    string? SkipperName,
    string? CatchZoneCode,
    string? LandedAt,
    string? RecordedBy);
