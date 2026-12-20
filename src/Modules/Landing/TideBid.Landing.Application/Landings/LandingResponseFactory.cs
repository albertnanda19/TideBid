using TideBid.Landing.Contracts.Landings;
using LandingAggregate = TideBid.Landing.Domain.Landings.Landing;

namespace TideBid.Landing.Application.Landings;

public static class LandingResponseFactory
{
    public static LandingResponse FromLanding(LandingAggregate landing)
    {
        ArgumentNullException.ThrowIfNull(landing);
        return new LandingResponse(
            landing.Id.Value,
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
