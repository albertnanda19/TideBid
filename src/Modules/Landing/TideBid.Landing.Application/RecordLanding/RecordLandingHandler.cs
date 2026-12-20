using FluentValidation;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Contracts.Landings;
using TideBid.Landing.Domain.Landings;
using LandingAggregate = TideBid.Landing.Domain.Landings.Landing;

namespace TideBid.Landing.Application.RecordLanding;

public sealed class RecordLandingHandler
{
    private readonly ILandingRepository _repository;

    private readonly IValidator<RecordLandingCommand> _validator;

    private readonly TimeProvider _timeProvider;

    public RecordLandingHandler(
        ILandingRepository repository,
        IValidator<RecordLandingCommand> validator,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _validator = validator;
        _timeProvider = timeProvider;
    }

    public async Task<Result<LandingResponse>> HandleAsync(RecordLandingCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var validation = await _validator.ValidateAsync(command, cancellationToken).ConfigureAwait(false);
        if (!validation.IsValid)
        {
            return Result<LandingResponse>.Failure(validation.Errors
                .Select(failure => Error.Validation(failure.ErrorCode ?? LandingErrorCodes.ValidationFailed, failure.ErrorMessage))
                .ToList());
        }

        var now = _timeProvider.GetUtcNow();
        var declaration = LandingDeclaration.TryCreate(
            command.VesselName,
            command.VesselRegistrationNumber,
            command.SkipperName,
            command.CatchZoneCode,
            command.LandedAt,
            now);
        if (declaration.IsFailure)
        {
            return Result<LandingResponse>.Failure(declaration.Errors);
        }

        var recorded = LandingAggregate.Record(
            LandingId.Create(_timeProvider),
            declaration.Value,
            command.RecordedBy!,
            now);
        if (recorded.IsFailure)
        {
            return Result<LandingResponse>.Failure(recorded.Errors);
        }

        var landing = recorded.Value;
        var appended = await _repository.AppendAsync(landing.Id, 0, landing.DomainEvents, cancellationToken).ConfigureAwait(false);
        if (appended.IsFailure)
        {
            return Result<LandingResponse>.Failure(appended.Errors);
        }

        return Result<LandingResponse>.Success(LandingResponseFactory.FromLanding(landing));
    }
}
