using TideBid.BuildingBlocks.Domain;
using TideBid.BuildingBlocks.Money;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Domain.Landings;

namespace TideBid.Landing.Domain.Lots;

public sealed class Lot : AggregateRoot<LotId>
{
    private Lot(LotId id)
        : base(id)
    {
        LandingId = default;
        Species = default;
        Weight = default;
        ReservePricePerKg = default;
        CreatedBy = string.Empty;
    }

    public LandingId LandingId { get; private set; }

    public Species Species { get; private set; }

    public Weight Weight { get; private set; }

    public Money ReservePricePerKg { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public string CreatedBy { get; private set; }

    public LotGrade? Grade { get; private set; }

    public DateTimeOffset? GradedAtUtc { get; private set; }

    public string? GradedBy { get; private set; }

    public Guid? ScheduledSessionId { get; private set; }

    public long Version { get; private set; }

    public bool IsGraded => Grade.HasValue;

    public bool IsScheduled => ScheduledSessionId.HasValue;

    public static Result<Lot> Register(
        LotId id,
        LandingId landingId,
        Species species,
        Weight weight,
        Money reservePricePerKg,
        string createdBy,
        DateTimeOffset createdAtUtc)
    {
        if (id.Value == Guid.Empty)
        {
            return Result<Lot>.Failure(Error.Validation(LotErrorCodes.IdRequired, "Lot id is required."));
        }

        if (landingId.Value == Guid.Empty)
        {
            return Result<Lot>.Failure(Error.Validation(LotErrorCodes.LandingIdRequired, "Landing id is required."));
        }

        if (string.IsNullOrWhiteSpace(createdBy))
        {
            return Result<Lot>.Failure(Error.Validation(LotErrorCodes.CreatedByRequired, "Creator identity is required."));
        }

        var lot = new Lot(id);
        var registered = new LotRegistered(
            id,
            landingId,
            species.Code,
            weight.Kilograms,
            reservePricePerKg.AmountRupiah,
            createdAtUtc.ToUniversalTime(),
            createdBy.Trim());
        lot.Apply(registered);
        lot.AddDomainEvent(registered);
        return Result<Lot>.Success(lot);
    }

    public static Lot Restore(LotId id, IEnumerable<IDomainEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        var lot = new Lot(id);
        bool started = false;
        bool graded = false;
        bool scheduled = false;
        foreach (var domainEvent in events)
        {
            switch (domainEvent)
            {
                case LotRegistered registered:
                    if (started || registered.LotId != id)
                    {
                        throw new InvalidOperationException("Lot stream must start with a matching LotRegistered event.");
                    }

                    lot.Apply(registered);
                    started = true;
                    break;
                case LotGraded gradedEvent:
                    if (!started || graded || gradedEvent.LotId != id)
                    {
                        throw new InvalidOperationException("Lot stream is missing its LotRegistered event.");
                    }

                    lot.Apply(gradedEvent);
                    graded = true;
                    break;
                case LotScheduled scheduledEvent:
                    if (!started || scheduledEvent.LotId != id)
                    {
                        throw new InvalidOperationException("Lot stream is missing its LotRegistered event.");
                    }

                    lot.Apply(scheduledEvent);
                    scheduled = true;
                    break;
                case LotDescheduled descheduledEvent:
                    if (!started
                        || !scheduled
                        || descheduledEvent.LotId != id
                        || descheduledEvent.AuctionSessionId != lot.ScheduledSessionId)
                    {
                        throw new InvalidOperationException("Lot stream deschedules a session the lot is not scheduled for.");
                    }

                    lot.Apply(descheduledEvent);
                    scheduled = false;
                    break;
                default:
                    throw new InvalidOperationException($"Unknown lot event type '{domainEvent.GetType().Name}'.");
            }
        }

        if (!started)
        {
            throw new InvalidOperationException("Lot stream must start with a LotRegistered event.");
        }

        return lot;
    }

    public Result AssignGrade(LotGrade grade, string gradedBy, DateTimeOffset gradedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(gradedBy))
        {
            return Result.Failure(Error.Validation(LotErrorCodes.CreatedByRequired, "Grader identity is required."));
        }

        if (IsGraded)
        {
            return Result.Failure(Error.Conflict(LotErrorCodes.AlreadyGraded, "The lot has already been graded."));
        }

        var graded = new LotGraded(Id, grade.Value.ToString(), gradedAtUtc.ToUniversalTime(), gradedBy.Trim());
        Apply(graded);
        AddDomainEvent(graded);
        return Result.Success();
    }

    public Result Schedule(Guid auctionSessionId, DateTimeOffset scheduledAtUtc)
    {
        if (auctionSessionId == Guid.Empty)
        {
            return Result.Failure(Error.Validation(LotErrorCodes.AuctionSessionIdRequired, "Auction session id is required."));
        }

        if (ScheduledSessionId == auctionSessionId)
        {
            return Result.Failure(Error.Conflict(LotErrorCodes.AlreadyScheduled, "The lot is already scheduled for this auction session."));
        }

        var scheduled = new LotScheduled(Id, auctionSessionId, scheduledAtUtc.ToUniversalTime());
        Apply(scheduled);
        AddDomainEvent(scheduled);
        return Result.Success();
    }

    public Result Deschedule(Guid auctionSessionId, DateTimeOffset descheduledAtUtc)
    {
        if (auctionSessionId == Guid.Empty)
        {
            return Result.Failure(Error.Validation(LotErrorCodes.AuctionSessionIdRequired, "Auction session id is required."));
        }

        if (ScheduledSessionId != auctionSessionId)
        {
            return Result.Failure(Error.Conflict(LotErrorCodes.NotScheduled, "The lot is not scheduled for this auction session."));
        }

        var descheduled = new LotDescheduled(Id, auctionSessionId, descheduledAtUtc.ToUniversalTime());
        Apply(descheduled);
        AddDomainEvent(descheduled);
        return Result.Success();
    }

    private void Apply(LotRegistered registered)
    {
        LandingId = registered.LandingId;
        Species = Species.FromValidated(registered.SpeciesCode);
        Weight = Weight.FromValidated(registered.WeightKg);
        ReservePricePerKg = Money.FromRupiah(registered.ReservePricePerKgRupiah);
        CreatedAtUtc = registered.CreatedAtUtc.ToUniversalTime();
        CreatedBy = registered.CreatedBy;
        Version++;
    }

    private void Apply(LotGraded graded)
    {
        Grade = LotGrade.FromValidated(graded.Grade);
        GradedAtUtc = graded.GradedAtUtc.ToUniversalTime();
        GradedBy = graded.GradedBy;
        Version++;
    }

    private void Apply(LotScheduled scheduled)
    {
        ScheduledSessionId = scheduled.AuctionSessionId;
        Version++;
    }

    private void Apply(LotDescheduled descheduled)
    {
        ScheduledSessionId = null;
        Version++;
    }
}
