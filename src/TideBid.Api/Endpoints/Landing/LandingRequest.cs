namespace TideBid.Api.Endpoints.Landing;

internal sealed record LandingRequest(
    string? VesselName,
    string? VesselRegistrationNumber,
    string? SkipperName,
    string? CatchZoneCode,
    string? LandedAt);
