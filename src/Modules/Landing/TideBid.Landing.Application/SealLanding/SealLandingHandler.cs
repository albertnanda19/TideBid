using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Contracts.Landings;
using TideBid.Landing.Domain.Landings;

namespace TideBid.Landing.Application.SealLanding;

public sealed class SealLandingHandler
{
    private readonly ILandingRepository _repository;

    private readonly TimeProvider _timeProvider;

    public SealLandingHandler(ILandingRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task<Result<LandingResponse>> HandleAsync(SealLandingCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.LandingId.Value == Guid.Empty)
        {
            return Result<LandingResponse>.Failure(Error.Validation(
                LandingErrorCodes.IdRequired,
                "Landing id is required."));
        }

        if (string.IsNullOrWhiteSpace(command.SealedBy))
        {
            return Result<LandingResponse>.Failure(Error.Validation(
                LandingErrorCodes.SealedByRequired,
                "Sealer identity is required."));
        }

        var landing = await _repository.LoadAsync(command.LandingId, cancellationToken).ConfigureAwait(false);
        if (landing is null)
        {
            return Result<LandingResponse>.Failure(Error.NotFound(
                LandingErrorCodes.NotFound,
                "Landing was not found."));
        }

        long versionBefore = landing.Version;
        var sealedResult = landing.Seal(command.SealedBy, _timeProvider.GetUtcNow());
        if (sealedResult.IsFailure)
        {
            return Result<LandingResponse>.Failure(sealedResult.Errors);
        }

        if (landing.DomainEvents.Count > 0)
        {
            var appended = await _repository.AppendAsync(
                landing.Id,
                versionBefore,
                landing.DomainEvents,
                cancellationToken).ConfigureAwait(false);
            if (appended.IsFailure)
            {
                return Result<LandingResponse>.Failure(appended.Errors);
            }
        }

        return Result<LandingResponse>.Success(LandingResponseFactory.FromLanding(landing));
    }
}
