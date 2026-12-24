using FluentValidation;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Application.Lots;
using TideBid.Landing.Contracts.Lots;
using TideBid.Landing.Domain.Landings;
using TideBid.Landing.Domain.Lots;
using LandingAggregate = TideBid.Landing.Domain.Landings.Landing;

namespace TideBid.Landing.Application.CreateLot;

public sealed class CreateLotHandler
{
    private readonly ILandingRepository _landingRepository;

    private readonly ILotRepository _lotRepository;

    private readonly IValidator<CreateLotCommand> _validator;

    private readonly TimeProvider _timeProvider;

    public CreateLotHandler(
        ILandingRepository landingRepository,
        ILotRepository lotRepository,
        IValidator<CreateLotCommand> validator,
        TimeProvider timeProvider)
    {
        _landingRepository = landingRepository;
        _lotRepository = lotRepository;
        _validator = validator;
        _timeProvider = timeProvider;
    }

    public async Task<Result<LotResponse>> HandleAsync(CreateLotCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var validation = await _validator.ValidateAsync(command, cancellationToken).ConfigureAwait(false);
        if (!validation.IsValid)
        {
            return Result<LotResponse>.Failure(validation.Errors
                .Select(failure => Error.Validation(failure.ErrorCode ?? LotErrorCodes.ValidationFailed, failure.ErrorMessage))
                .ToList());
        }

        var declaration = LotDeclaration.TryCreate(
            command.SpeciesCode,
            command.Grade,
            command.WeightKg,
            command.ReservePricePerKgRupiah);
        if (declaration.IsFailure)
        {
            return Result<LotResponse>.Failure(declaration.Errors);
        }

        var now = _timeProvider.GetUtcNow();
        var landingId = LandingId.FromGuid(command.LandingId);
        var landing = await _landingRepository.LoadAsync(landingId, cancellationToken).ConfigureAwait(false);
        if (landing is null)
        {
            return Result<LotResponse>.Failure(Error.NotFound(
                LotErrorCodes.LandingNotFound,
                "Landing was not found."));
        }

        var registered = Lot.Register(
            LotId.Create(_timeProvider),
            landingId,
            declaration.Value.Species,
            declaration.Value.Weight,
            declaration.Value.ReservePricePerKg,
            command.CreatedBy!,
            now);
        if (registered.IsFailure)
        {
            return Result<LotResponse>.Failure(registered.Errors);
        }

        var lot = registered.Value;
        var graded = lot.AssignGrade(declaration.Value.Grade, command.CreatedBy!, now);
        if (graded.IsFailure)
        {
            return Result<LotResponse>.Failure(graded.Errors);
        }

        long expectedLandingVersion = landing.Version;
        LandingAggregate? landingToSeal = null;
        if (!landing.IsSealed)
        {
            var sealedResult = landing.Seal(command.CreatedBy!, now);
            if (sealedResult.IsFailure)
            {
                return Result<LotResponse>.Failure(sealedResult.Errors);
            }

            landingToSeal = landing;
        }

        var appended = await _lotRepository.AppendNewLotAsync(lot, landingToSeal, expectedLandingVersion, cancellationToken).ConfigureAwait(false);
        if (appended.IsFailure)
        {
            return Result<LotResponse>.Failure(appended.Errors);
        }

        return Result<LotResponse>.Success(LotResponseFactory.FromLot(lot));
    }
}
