using TideBid.BuildingBlocks.Domain;

namespace TideBid.Landing.Domain.Lots;

public sealed record LotGraded(
    LotId LotId,
    string Grade,
    DateTimeOffset GradedAtUtc,
    string GradedBy) : IDomainEvent;
