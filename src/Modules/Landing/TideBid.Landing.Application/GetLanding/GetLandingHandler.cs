using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Domain.Landings;

namespace TideBid.Landing.Application.GetLanding;

public sealed class GetLandingHandler
{
    private readonly ILandingRepository _repository;

    public GetLandingHandler(ILandingRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<LandingResponse>> HandleAsync(GetLandingQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.LandingId.Value == Guid.Empty)
        {
            return Result<LandingResponse>.Failure(Error.Validation(
                LandingErrorCodes.IdRequired,
                "Landing id is required."));
        }

        var landing = await _repository.LoadAsync(query.LandingId, cancellationToken).ConfigureAwait(false);
        if (landing is null)
        {
            return Result<LandingResponse>.Failure(Error.NotFound(
                LandingErrorCodes.NotFound,
                "Landing was not found."));
        }

        return Result<LandingResponse>.Success(LandingResponse.FromLanding(landing));
    }
}
