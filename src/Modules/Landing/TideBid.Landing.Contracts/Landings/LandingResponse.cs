namespace TideBid.Landing.Contracts.Landings;

public sealed record LandingResponse(
    Guid LandingId,
    string VesselName,
    string VesselRegistrationNumber,
    string SkipperName,
    string CatchZoneCode,
    DateTimeOffset LandedAtUtc,
    DateTimeOffset RecordedAtUtc,
    string RecordedBy,
    bool IsSealed,
    long Version);
