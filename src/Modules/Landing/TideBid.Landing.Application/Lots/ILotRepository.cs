using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Domain.Lots;
using LandingAggregate = TideBid.Landing.Domain.Landings.Landing;

namespace TideBid.Landing.Application.Lots;

public interface ILotRepository
{
    Task<Lot?> LoadAsync(LotId id, CancellationToken cancellationToken = default);

    Task<Result<long>> AppendNewLotAsync(
        Lot lot,
        LandingAggregate? landingToSeal,
        long expectedLandingVersion,
        CancellationToken cancellationToken = default);
}
