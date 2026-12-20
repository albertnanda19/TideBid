using TideBid.Landing.Domain.Landings;
using LandingAggregate = TideBid.Landing.Domain.Landings.Landing;

namespace TideBid.Landing.Application.Landings;

public sealed record LandingResponse(
    LandingId LandingId,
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
    public static LandingResponse FromLanding(LandingAggregate landing)
    {
        ArgumentNullException.ThrowIfNull(landing);
        return new LandingResponse(
            landing.Id,
            landing.Vessel.Name,
            landing.Vessel.RegistrationNumber,
            landing.Skipper.Name,
            landing.CatchZone.Value,
            landing.LandedAt.Value.ToUniversalTime(),
            landing.RecordedAtUtc.ToUniversalTime(),
            landing.RecordedBy,
            landing.IsSealed,
            landing.Version);
    }
}
