namespace TideBid.Landing.Application.RecordLanding;

public sealed record RecordLandingCommand(
    string? VesselName,
    string? VesselRegistrationNumber,
    string? SkipperName,
    string? CatchZoneCode,
    string? LandedAt,
    string? RecordedBy);
