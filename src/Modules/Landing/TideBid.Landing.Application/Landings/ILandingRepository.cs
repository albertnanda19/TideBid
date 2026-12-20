using TideBid.BuildingBlocks.Domain;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Domain.Landings;
using LandingAggregate = TideBid.Landing.Domain.Landings.Landing;

namespace TideBid.Landing.Application.Landings;

public interface ILandingRepository
{
    Task<LandingAggregate?> LoadAsync(LandingId id, CancellationToken cancellationToken = default);

    Task<Result<long>> AppendAsync(
        LandingId id,
        long expectedVersion,
        IReadOnlyList<IDomainEvent> events,
        CancellationToken cancellationToken = default);
}
