using System.Diagnostics.CodeAnalysis;
using TideBid.BuildingBlocks.Domain;
using TideBid.BuildingBlocks.Results;

namespace TideBid.Landing.Domain.Landings;

[SuppressMessage("Naming", "CA1724:Type names should not match namespaces", Justification = "Landing is the canonical aggregate name of the Landing module.")]
public sealed class Landing : AggregateRoot<LandingId>
{
    private Landing(LandingId id)
        : base(id)
    {
        Vessel = default;
        Skipper = default;
        CatchZone = default;
        LandedAt = default;
        RecordedBy = string.Empty;
    }

    public Vessel Vessel { get; private set; }

    public Skipper Skipper { get; private set; }

    public CatchZone CatchZone { get; private set; }

    public LandedAt LandedAt { get; private set; }

    public DateTimeOffset RecordedAtUtc { get; private set; }

    public string RecordedBy { get; private set; }

    public bool IsSealed { get; private set; }

    public DateTimeOffset? SealedAtUtc { get; private set; }

    public long Version { get; private set; }

    public LandingDeclaration Declaration => new(Vessel, Skipper, CatchZone, LandedAt);

    public static Result<Landing> Record(
        LandingId id,
        LandingDeclaration declaration,
        string recordedBy,
        DateTimeOffset recordedAtUtc)
    {
        if (id.Value == Guid.Empty)
        {
            return Result<Landing>.Failure(Error.Validation(LandingErrorCodes.IdRequired, "Landing id is required."));
        }

        if (string.IsNullOrWhiteSpace(recordedBy))
        {
            return Result<Landing>.Failure(Error.Validation(LandingErrorCodes.RecordedByRequired, "Recorder identity is required."));
        }

        var landing = new Landing(id);
        var recorded = new LandingRecorded(
            id,
            declaration.Vessel.Name,
            declaration.Vessel.RegistrationNumber,
            declaration.Skipper.Name,
            declaration.CatchZone.Value,
            declaration.LandedAt.Value.ToUniversalTime(),
            recordedAtUtc.ToUniversalTime(),
            recordedBy.Trim());
        landing.Apply(recorded);
        landing.AddDomainEvent(recorded);
        return Result<Landing>.Success(landing);
    }

    public static Landing Restore(LandingId id, IEnumerable<IDomainEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        var landing = new Landing(id);
        bool started = false;
        foreach (var domainEvent in events)
        {
            switch (domainEvent)
            {
                case LandingRecorded recorded:
                    if (started || recorded.LandingId != id)
                    {
                        throw new InvalidOperationException("Landing stream must start with a matching LandingRecorded event.");
                    }

                    landing.Apply(recorded);
                    started = true;
                    break;
                case LandingCorrected corrected:
                    if (!started || corrected.LandingId != id)
                    {
                        throw new InvalidOperationException("Landing stream is missing its LandingRecorded event.");
                    }

                    landing.Apply(corrected);
                    break;
                case LandingSealed sealedEvent:
                    if (!started || sealedEvent.LandingId != id)
                    {
                        throw new InvalidOperationException("Landing stream is missing its LandingRecorded event.");
                    }

                    landing.Apply(sealedEvent);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown landing event type '{domainEvent.GetType().Name}'.");
            }
        }

        if (!started)
        {
            throw new InvalidOperationException("Landing stream must start with a LandingRecorded event.");
        }

        return landing;
    }

    public Result Correct(LandingDeclaration declaration, string correctedBy, DateTimeOffset correctedAtUtc, long expectedVersion)
    {
        if (string.IsNullOrWhiteSpace(correctedBy))
        {
            return Result.Failure(Error.Validation(LandingErrorCodes.CorrectedByRequired, "Corrector identity is required."));
        }

        if (IsSealed)
        {
            return Result.Failure(Error.Conflict(LandingErrorCodes.Sealed, "A sealed landing cannot be corrected."));
        }

        if (expectedVersion != Version)
        {
            return Result.Failure(Error.Conflict(
                LandingErrorCodes.VersionConflict,
                "The landing was changed after the expected version."));
        }

        if (declaration == Declaration)
        {
            return Result.Success();
        }

        var corrected = new LandingCorrected(
            Id,
            declaration.Vessel.Name,
            declaration.Vessel.RegistrationNumber,
            declaration.Skipper.Name,
            declaration.CatchZone.Value,
            declaration.LandedAt.Value.ToUniversalTime(),
            correctedAtUtc.ToUniversalTime(),
            correctedBy.Trim());
        Apply(corrected);
        AddDomainEvent(corrected);
        return Result.Success();
    }

    public Result Seal(string sealedBy, DateTimeOffset sealedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(sealedBy))
        {
            return Result.Failure(Error.Validation(LandingErrorCodes.SealedByRequired, "Sealer identity is required."));
        }

        if (IsSealed)
        {
            return Result.Success();
        }

        var sealedEvent = new LandingSealed(Id, sealedAtUtc.ToUniversalTime(), sealedBy.Trim());
        Apply(sealedEvent);
        AddDomainEvent(sealedEvent);
        return Result.Success();
    }

    private void Apply(LandingRecorded recorded)
    {
        Vessel = Vessel.FromValidated(recorded.VesselName, recorded.VesselRegistrationNumber);
        Skipper = Skipper.FromValidated(recorded.SkipperName);
        CatchZone = CatchZone.FromValidated(recorded.CatchZoneCode);
        LandedAt = LandedAt.FromUtc(recorded.LandedAtUtc);
        RecordedAtUtc = recorded.RecordedAtUtc.ToUniversalTime();
        RecordedBy = recorded.RecordedBy;
        Version++;
    }

    private void Apply(LandingCorrected corrected)
    {
        Vessel = Vessel.FromValidated(corrected.VesselName, corrected.VesselRegistrationNumber);
        Skipper = Skipper.FromValidated(corrected.SkipperName);
        CatchZone = CatchZone.FromValidated(corrected.CatchZoneCode);
        LandedAt = LandedAt.FromUtc(corrected.LandedAtUtc);
        Version++;
    }

    private void Apply(LandingSealed sealedEvent)
    {
        IsSealed = true;
        SealedAtUtc = sealedEvent.SealedAtUtc.ToUniversalTime();
        Version++;
    }
}
