using TideBid.Landing.Domain.Landings;

namespace TideBid.Landing.Application.SealLanding;

public sealed record SealLandingCommand(LandingId LandingId, string? SealedBy);
