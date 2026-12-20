using TideBid.BuildingBlocks.Domain;

namespace TideBid.Landing.Domain.Landings;

public sealed record LandingCorrected(
    LandingId LandingId,
    string VesselName,
    string VesselRegistrationNumber,
    string SkipperName,
    string CatchZoneCode,
    DateTimeOffset LandedAtUtc,
    DateTimeOffset CorrectedAtUtc,
    string CorrectedBy) : IDomainEvent;
