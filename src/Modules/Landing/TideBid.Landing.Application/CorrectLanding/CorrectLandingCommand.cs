using TideBid.Landing.Domain.Landings;

namespace TideBid.Landing.Application.CorrectLanding;

public sealed record CorrectLandingCommand(
    LandingId LandingId,
    string? VesselName,
    string? VesselRegistrationNumber,
    string? SkipperName,
    string? CatchZoneCode,
    string? LandedAt,
    string? CorrectedBy,
    long ExpectedVersion);
