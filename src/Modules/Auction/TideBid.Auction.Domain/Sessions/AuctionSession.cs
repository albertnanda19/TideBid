using TideBid.BuildingBlocks.Domain;
using TideBid.BuildingBlocks.Money;
using TideBid.BuildingBlocks.Results;

namespace TideBid.Auction.Domain.Sessions;

public sealed class AuctionSession : AggregateRoot<AuctionSessionId>
{
    public const int MaxLots = 100;

    public const long MaxStartingPricePerKgRupiah = 20000000L;

    public const int MinTickIntervalMilliseconds = 100;

    public const int MaxTickIntervalMilliseconds = 5000;

    private AuctionSession(
        AuctionSessionId id,
        IReadOnlyList<SessionLot> lots,
        TimeSpan tickInterval,
        string composedBy,
        DateTimeOffset composedAtUtc)
        : base(id)
    {
        Lots = lots;
        TickInterval = tickInterval;
        ComposedBy = composedBy;
        ComposedAtUtc = composedAtUtc;
    }

    public IReadOnlyList<SessionLot> Lots { get; }

    public TimeSpan TickInterval { get; }

    public string ComposedBy { get; }

    public DateTimeOffset ComposedAtUtc { get; }

    public bool IsCancelled { get; private set; }

    public string? CancelledBy { get; private set; }

    public DateTimeOffset? CancelledAtUtc { get; private set; }

    public bool IsActive => !IsCancelled;

    public static Result<AuctionSession> Compose(
        AuctionSessionId id,
        IReadOnlyList<AuctionSessionLotInput>? lots,
        int tickIntervalMilliseconds,
        string? composedBy,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        var errors = new List<Error>();
        if (id.Value == Guid.Empty)
        {
            errors.Add(Error.Validation(AuctionSessionErrorCodes.IdRequired, "Auction session id is required."));
        }

        string composer = composedBy?.Trim() ?? string.Empty;
        if (composer.Length == 0)
        {
            errors.Add(Error.Validation(AuctionSessionErrorCodes.ComposedByRequired, "Composer identity is required."));
        }

        if (tickIntervalMilliseconds < MinTickIntervalMilliseconds)
        {
            errors.Add(Error.Validation(AuctionSessionErrorCodes.TickIntervalTooSmall, "Tick interval must be at least 100 milliseconds."));
        } else if (tickIntervalMilliseconds > MaxTickIntervalMilliseconds)
        {
            errors.Add(Error.Validation(AuctionSessionErrorCodes.TickIntervalTooLarge, "Tick interval must not exceed 5000 milliseconds."));
        }

        var sessionLots = ValidateLots(lots, errors);
        if (errors.Count > 0)
        {
            return Result<AuctionSession>.Failure(errors);
        }

        var session = new AuctionSession(
            id,
            sessionLots!,
            TimeSpan.FromMilliseconds(tickIntervalMilliseconds),
            composer,
            timeProvider.GetUtcNow().ToUniversalTime());
        return Result<AuctionSession>.Success(session);
    }

    public Result Cancel(string? cancelledBy, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        var errors = new List<Error>();
        string canceller = cancelledBy?.Trim() ?? string.Empty;
        if (canceller.Length == 0)
        {
            errors.Add(Error.Validation(AuctionSessionErrorCodes.CancelledByRequired, "Canceller identity is required."));
        }

        if (IsCancelled)
        {
            errors.Add(Error.Conflict(AuctionSessionErrorCodes.AlreadyCancelled, "The auction session has already been cancelled."));
        }

        if (errors.Count > 0)
        {
            return Result.Failure(errors);
        }

        IsCancelled = true;
        CancelledBy = canceller;
        CancelledAtUtc = timeProvider.GetUtcNow().ToUniversalTime();
        return Result.Success();
    }

    public static AuctionSession Restore(
        AuctionSessionId id,
        IReadOnlyList<SessionLot> lots,
        TimeSpan tickInterval,
        string composedBy,
        DateTimeOffset composedAtUtc,
        bool isCancelled,
        string? cancelledBy,
        DateTimeOffset? cancelledAtUtc)
    {
        ArgumentNullException.ThrowIfNull(lots);
        ArgumentException.ThrowIfNullOrWhiteSpace(composedBy);
        var session = new AuctionSession(id, lots.ToArray(), tickInterval, composedBy, composedAtUtc);
        if (isCancelled)
        {
            session.IsCancelled = true;
            session.CancelledBy = cancelledBy;
            session.CancelledAtUtc = cancelledAtUtc;
        }

        return session;
    }

    private static SessionLot[]? ValidateLots(IReadOnlyList<AuctionSessionLotInput>? lots, List<Error> errors)
    {
        if (lots is null || lots.Count == 0)
        {
            errors.Add(Error.Validation(AuctionSessionErrorCodes.LotsRequired, "An auction session requires at least one lot."));
            return null;
        }

        if (lots.Count > MaxLots)
        {
            errors.Add(Error.Validation(AuctionSessionErrorCodes.TooManyLots, "An auction session must not contain more than 100 lots."));
        }

        var seenLotIds = new HashSet<Guid>();
        var sessionLots = new List<SessionLot>(lots.Count);
        foreach (var lot in lots)
        {
            var sessionLot = ValidateLot(lot, seenLotIds, errors);
            if (sessionLot is not null)
            {
                sessionLots.Add(sessionLot);
            }
        }

        return sessionLots.ToArray();
    }

    private static SessionLot? ValidateLot(AuctionSessionLotInput lot, HashSet<Guid> seenLotIds, List<Error> errors)
    {
        int errorsBefore = errors.Count;
        if (lot.LotId == Guid.Empty)
        {
            errors.Add(Error.Validation(AuctionSessionErrorCodes.LotIdRequired, "A lot id is required for every lot in the session."));
        } else if (!seenLotIds.Add(lot.LotId))
        {
            errors.Add(Error.Validation(AuctionSessionErrorCodes.DuplicateLotId, "Each lot may appear only once in an auction session."));
        }

        if (lot.ReservePricePerKgRupiah <= 0L)
        {
            errors.Add(Error.Validation(AuctionSessionErrorCodes.ReservePriceNotPositive, "The reserve price snapshot must be greater than zero rupiah."));
        }

        if (lot.StartingPricePerKgRupiah <= lot.ReservePricePerKgRupiah)
        {
            errors.Add(Error.Validation(
                AuctionSessionErrorCodes.StartingPriceNotAboveReservePrice,
                "The starting price must be greater than the reserve price snapshot."));
        }

        if (lot.StartingPricePerKgRupiah > MaxStartingPricePerKgRupiah)
        {
            errors.Add(Error.Validation(
                AuctionSessionErrorCodes.StartingPriceTooLarge,
                "The starting price must not exceed 20000000 rupiah per kilogram."));
        }

        if (lot.PriceStepPerKgRupiah <= 0L)
        {
            errors.Add(Error.Validation(AuctionSessionErrorCodes.PriceStepNotPositive, "The price step must be greater than zero rupiah."));
        } else if (lot.PriceStepPerKgRupiah > lot.StartingPricePerKgRupiah - lot.ReservePricePerKgRupiah)
        {
            errors.Add(Error.Validation(
                AuctionSessionErrorCodes.PriceStepTooLarge,
                "The price step must not exceed the difference between the starting price and the reserve price snapshot."));
        }

        return errors.Count == errorsBefore
            ? new SessionLot(
                lot.LotId,
                Money.FromRupiah(lot.ReservePricePerKgRupiah),
                Money.FromRupiah(lot.StartingPricePerKgRupiah),
                Money.FromRupiah(lot.PriceStepPerKgRupiah))
            : null;
    }
}
