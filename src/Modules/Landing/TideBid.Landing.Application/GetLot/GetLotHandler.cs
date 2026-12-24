using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.Lots;
using TideBid.Landing.Contracts.Lots;
using TideBid.Landing.Domain.Lots;

namespace TideBid.Landing.Application.GetLot;

public sealed class GetLotHandler
{
    private readonly ILotRepository _repository;

    public GetLotHandler(ILotRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<LotResponse>> HandleAsync(GetLotQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.LotId == Guid.Empty)
        {
            return Result<LotResponse>.Failure(Error.Validation(
                LotErrorCodes.IdRequired,
                "Lot id is required."));
        }

        var lot = await _repository.LoadAsync(LotId.FromGuid(query.LotId), cancellationToken).ConfigureAwait(false);
        if (lot is null)
        {
            return Result<LotResponse>.Failure(Error.NotFound(
                LotErrorCodes.NotFound,
                "Lot was not found."));
        }

        return Result<LotResponse>.Success(LotResponseFactory.FromLot(lot));
    }
}
