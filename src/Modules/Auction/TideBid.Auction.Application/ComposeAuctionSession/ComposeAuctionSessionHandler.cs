using Marten;
using TideBid.Auction.Application.Sessions;
using TideBid.Auction.Contracts.Sessions;
using TideBid.Auction.Contracts.V1;
using TideBid.Auction.Domain.Sessions;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Contracts.Lots;
using Wolverine;

namespace TideBid.Auction.Application.ComposeAuctionSession;

public static class ComposeAuctionSessionHandler
{
    public static async Task<Result<AuctionSessionResponse>> Handle(
        ComposeAuctionSessionCommand command,
        IDocumentSession session,
        IMessageBus bus,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(timeProvider);
        var shapeErrors = ValidateShape(command);
        if (shapeErrors.Count > 0)
        {
            return Result<AuctionSessionResponse>.Failure(shapeErrors);
        }

        var inputs = new List<AuctionSessionLotInput>(command.Lots.Count);
        foreach (var lot in command.Lots)
        {
            var lotResult = await bus.InvokeAsync<Result<LotResponse>>(new GetLotQuery(lot.LotId), cancellationToken).ConfigureAwait(false);
            if (lotResult.IsFailure)
            {
                if (lotResult.Errors.Any(error => error.Type == ErrorType.NotFound))
                {
                    return Result<AuctionSessionResponse>.Failure(Error.NotFound(
                        AuctionSessionErrorCodes.LotNotFound,
                        "Lot was not found."));
                }

                return Result<AuctionSessionResponse>.Failure(lotResult.Errors);
            }

            inputs.Add(new AuctionSessionLotInput(
                lot.LotId,
                lotResult.Value.ReservePricePerKgRupiah,
                lot.StartingPricePerKgRupiah,
                lot.PriceStepPerKgRupiah));
        }

        var composed = AuctionSession.Compose(
            AuctionSessionId.Create(timeProvider),
            inputs,
            command.TickIntervalMilliseconds,
            command.ComposedBy,
            timeProvider);
        if (composed.IsFailure)
        {
            return Result<AuctionSessionResponse>.Failure(composed.Errors);
        }

        var sessionAggregate = composed.Value;
        foreach (var lot in sessionAggregate.Lots)
        {
            var existingLock = await session.LoadAsync<AuctionLotLockDocument>(lot.LotId, cancellationToken).ConfigureAwait(false);
            if (existingLock is not null)
            {
                return Result<AuctionSessionResponse>.Failure(Error.Conflict(
                    AuctionSessionErrorCodes.LotAlreadyInActiveSession,
                    "A lot is already scheduled in an active auction session."));
            }
        }

        session.Insert(AuctionSessionDocumentMapper.FromDomain(sessionAggregate));
        foreach (var lot in sessionAggregate.Lots)
        {
            session.Insert(new AuctionLotLockDocument
            {
                Id = lot.LotId,
                AuctionSessionId = sessionAggregate.Id.Value,
            });
        }

        var lotIds = sessionAggregate.Lots.Select(lot => lot.LotId).ToArray();
        await bus.PublishAsync(new AuctionSessionComposed(sessionAggregate.Id.Value, lotIds)).ConfigureAwait(false);
        return Result<AuctionSessionResponse>.Success(AuctionSessionDocumentMapper.ToResponse(sessionAggregate));
    }

    private static List<Error> ValidateShape(ComposeAuctionSessionCommand command)
    {
        var errors = new List<Error>();
        if (string.IsNullOrWhiteSpace(command.ComposedBy))
        {
            errors.Add(Error.Validation(AuctionSessionErrorCodes.ComposedByRequired, "Composer identity is required."));
        }

        if (command.TickIntervalMilliseconds < AuctionSession.MinTickIntervalMilliseconds)
        {
            errors.Add(Error.Validation(AuctionSessionErrorCodes.TickIntervalTooSmall, "Tick interval must be at least 100 milliseconds."));
        } else if (command.TickIntervalMilliseconds > AuctionSession.MaxTickIntervalMilliseconds)
        {
            errors.Add(Error.Validation(AuctionSessionErrorCodes.TickIntervalTooLarge, "Tick interval must not exceed 5000 milliseconds."));
        }

        if (command.Lots is null || command.Lots.Count == 0)
        {
            errors.Add(Error.Validation(AuctionSessionErrorCodes.LotsRequired, "An auction session requires at least one lot."));
            return errors;
        }

        if (command.Lots.Count > AuctionSession.MaxLots)
        {
            errors.Add(Error.Validation(AuctionSessionErrorCodes.TooManyLots, "An auction session must not contain more than 100 lots."));
        }

        var seenLotIds = new HashSet<Guid>();
        foreach (var lot in command.Lots)
        {
            if (lot.LotId == Guid.Empty)
            {
                errors.Add(Error.Validation(AuctionSessionErrorCodes.LotIdRequired, "A lot id is required for every lot in the session."));
            } else if (!seenLotIds.Add(lot.LotId))
            {
                errors.Add(Error.Validation(AuctionSessionErrorCodes.DuplicateLotId, "Each lot may appear only once in an auction session."));
            }
        }

        return errors;
    }
}
