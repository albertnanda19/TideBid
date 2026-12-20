using FluentValidation;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Contracts.Landings;
using TideBid.Landing.Domain.Landings;

namespace TideBid.Landing.Application.CorrectLanding;

public sealed class CorrectLandingHandler
{
    private readonly ILandingRepository _repository;

    private readonly IValidator<CorrectLandingCommand> _validator;

    private readonly TimeProvider _timeProvider;

    public CorrectLandingHandler(
        ILandingRepository repository,
        IValidator<CorrectLandingCommand> validator,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _validator = validator;
        _timeProvider = timeProvider;
    }

    public async Task<Result<LandingResponse>> HandleAsync(CorrectLandingCommand command, CancellationToken cancellationToken)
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

        var landing = await _repository.LoadAsync(LandingId.FromGuid(command.LandingId), cancellationToken).ConfigureAwait(false);
        if (landing is null)
        {
            return Result<LandingResponse>.Failure(Error.NotFound(
                LandingErrorCodes.NotFound,
                "Landing was not found."));
        }

        var corrected = landing.Correct(declaration.Value, command.CorrectedBy!, now, command.ExpectedVersion);
        if (corrected.IsFailure)
        {
            return Result<LandingResponse>.Failure(corrected.Errors);
        }

        if (landing.DomainEvents.Count > 0)
        {
            var appended = await _repository.AppendAsync(
                landing.Id,
                command.ExpectedVersion,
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
