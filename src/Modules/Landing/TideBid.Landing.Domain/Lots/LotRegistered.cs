using TideBid.BuildingBlocks.Domain;
using TideBid.Landing.Domain.Landings;

namespace TideBid.Landing.Domain.Lots;

public sealed record LotRegistered(
    LotId LotId,
    LandingId LandingId,
    string SpeciesCode,
    decimal WeightKg,
    long ReservePricePerKgRupiah,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : IDomainEvent;
