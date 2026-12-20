using TideBid.BuildingBlocks.Domain;

namespace TideBid.Landing.Domain.Landings;

public sealed record LandingRecorded(
    LandingId LandingId,
    string VesselName,
    string VesselRegistrationNumber,
    string SkipperName,
    string CatchZoneCode,
    DateTimeOffset LandedAtUtc,
    DateTimeOffset RecordedAtUtc,
    string RecordedBy) : IDomainEvent;
