using TideBid.BuildingBlocks.Domain;

namespace TideBid.Landing.Domain.Landings;

public sealed record LandingSealed(
    LandingId LandingId,
    DateTimeOffset SealedAtUtc,
    string SealedBy) : IDomainEvent;
