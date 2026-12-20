using TideBid.Landing.Contracts.Landings;

namespace TideBid.Api.Endpoints.Landing;

internal sealed record LandingRepresentation(
    Guid LandingId,
    string VesselName,
    string VesselRegistrationNumber,
    string SkipperName,
    string CatchZoneCode,
    DateTimeOffset LandedAtUtc,
    DateTimeOffset RecordedAtUtc,
    string RecordedBy,
    bool IsSealed,
    long Version)
{
    public static LandingRepresentation FromLanding(LandingResponse landing)
    {
        ArgumentNullException.ThrowIfNull(landing);
        return new LandingRepresentation(
            landing.LandingId,
            landing.VesselName,
            landing.VesselRegistrationNumber,
            landing.SkipperName,
            landing.CatchZoneCode,
            landing.LandedAtUtc,
            landing.RecordedAtUtc,
            landing.RecordedBy,
            landing.IsSealed,
            landing.Version);
    }
}
