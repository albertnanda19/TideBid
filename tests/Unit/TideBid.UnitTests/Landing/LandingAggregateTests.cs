using System.Diagnostics.CodeAnalysis;
using Shouldly;
using TideBid.BuildingBlocks.Domain;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Domain.Landings;
using LandingAggregate = TideBid.Landing.Domain.Landings.Landing;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-01")]
public sealed class LandingAggregateTests
{
    private static readonly LandingId _id = LandingId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ab"));

    private static readonly DateTimeOffset _now = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _later = new(2026, 1, 2, 5, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Record_WithValidDeclaration_ProducesLandingRecordedEventAndVersionOne()
    {
        var result = LandingAggregate.Record(_id, ValidDeclaration(), "officer-1", _now);

        result.IsSuccess.ShouldBeTrue();
        var landing = result.Value;
        landing.Id.ShouldBe(_id);
        landing.Version.ShouldBe(1);
        landing.IsSealed.ShouldBeFalse();
        landing.RecordedBy.ShouldBe("officer-1");
        landing.RecordedAtUtc.ShouldBe(_now);
        landing.DomainEvents.Count.ShouldBe(1);
        var recorded = landing.DomainEvents[0].ShouldBeOfType<LandingRecorded>();
        recorded.LandingId.ShouldBe(_id);
        recorded.VesselName.ShouldBe("KM Sinar");
        recorded.VesselRegistrationNumber.ShouldBe("REG-001");
        recorded.SkipperName.ShouldBe("Budi");
        recorded.CatchZoneCode.ShouldBe("571");
        recorded.LandedAtUtc.ShouldBe(new DateTimeOffset(2026, 1, 2, 3, 0, 0, TimeSpan.Zero));
        recorded.RecordedAtUtc.ShouldBe(_now);
        recorded.RecordedBy.ShouldBe("officer-1");
    }

    [Fact]
    public void Record_WithEmptyId_ReturnsValidationError()
    {
        var result = LandingAggregate.Record(LandingId.Empty, ValidDeclaration(), "officer-1", _now);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.IdRequired);
        result.Errors[0].Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void Record_WithMissingRecorder_ReturnsValidationError()
    {
        var result = LandingAggregate.Record(_id, ValidDeclaration(), "  ", _now);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.RecordedByRequired);
    }

    [Fact]
    public void Correct_WithNewValues_ProducesLandingCorrectedEventAndKeepsOriginalRecordedEvent()
    {
        var landing = RecordedLanding();
        var originalRecorded = landing.DomainEvents[0];

        var result = landing.Correct(CorrectedDeclaration(), "officer-2", _later, landing.Version);

        result.IsSuccess.ShouldBeTrue();
        landing.Version.ShouldBe(2);
        landing.Vessel.Name.ShouldBe("KM Baru");
        landing.CatchZone.ShouldBe(CatchZone.Wpp712);
        landing.DomainEvents.Count.ShouldBe(2);
        landing.DomainEvents[0].ShouldBeSameAs(originalRecorded);
        var corrected = landing.DomainEvents[1].ShouldBeOfType<LandingCorrected>();
        corrected.LandingId.ShouldBe(_id);
        corrected.VesselName.ShouldBe("KM Baru");
        corrected.SkipperName.ShouldBe("Andi");
        corrected.CatchZoneCode.ShouldBe("712");
        corrected.CorrectedAtUtc.ShouldBe(_later);
        corrected.CorrectedBy.ShouldBe("officer-2");
        landing.RecordedBy.ShouldBe("officer-1");
        landing.RecordedAtUtc.ShouldBe(_now);
    }

    [Fact]
    public void Correct_WithIdenticalValues_SucceedsWithoutNewEvent()
    {
        var landing = RecordedLanding();

        var result = landing.Correct(ValidDeclaration(), "officer-2", _later, landing.Version);

        result.IsSuccess.ShouldBeTrue();
        landing.Version.ShouldBe(1);
        landing.DomainEvents.Count.ShouldBe(1);
    }

    [Fact]
    public void Correct_WithStaleExpectedVersion_ReturnsVersionConflict()
    {
        var landing = RecordedLanding();

        var result = landing.Correct(CorrectedDeclaration(), "officer-2", _later, landing.Version + 5);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.VersionConflict);
        result.Errors[0].Type.ShouldBe(ErrorType.Conflict);
        landing.Version.ShouldBe(1);
        landing.DomainEvents.Count.ShouldBe(1);
    }

    [Fact]
    public void Correct_WithMissingCorrector_ReturnsValidationError()
    {
        var landing = RecordedLanding();

        var result = landing.Correct(CorrectedDeclaration(), " ", _later, landing.Version);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.CorrectedByRequired);
        result.Errors[0].Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void Seal_ProducesLandingSealedEventOnceAndIsIdempotent()
    {
        var landing = RecordedLanding();

        var first = landing.Seal("auctioneer-1", _later);
        var second = landing.Seal("auctioneer-1", _later);

        first.IsSuccess.ShouldBeTrue();
        second.IsSuccess.ShouldBeTrue();
        landing.IsSealed.ShouldBeTrue();
        landing.SealedAtUtc.ShouldBe(_later);
        landing.Version.ShouldBe(2);
        landing.DomainEvents.Count.ShouldBe(2);
        var sealedEvent = landing.DomainEvents[1].ShouldBeOfType<LandingSealed>();
        sealedEvent.LandingId.ShouldBe(_id);
        sealedEvent.SealedAtUtc.ShouldBe(_later);
        sealedEvent.SealedBy.ShouldBe("auctioneer-1");
    }

    [Fact]
    public void Seal_WithMissingSealer_ReturnsValidationError()
    {
        var landing = RecordedLanding();

        var result = landing.Seal("", _later);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.SealedByRequired);
    }

    [Fact]
    public void Correct_AfterSeal_ReturnsSealedConflictEvenWithIdenticalValues()
    {
        var landing = RecordedLanding();
        landing.Seal("auctioneer-1", _later);
        landing.ClearDomainEvents();

        var result = landing.Correct(ValidDeclaration(), "officer-2", _later, landing.Version);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.Sealed);
        result.Errors[0].Type.ShouldBe(ErrorType.Conflict);
        landing.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void Restore_FromRecordCorrectSealEvents_RebuildsIdenticalState()
    {
        var landing = RecordedLanding();
        landing.Correct(CorrectedDeclaration(), "officer-2", _later, landing.Version);
        landing.Seal("auctioneer-1", _later);
        var events = landing.DomainEvents.ToList();

        var restored = LandingAggregate.Restore(_id, events);

        restored.DomainEvents.ShouldBeEmpty();
        restored.Version.ShouldBe(landing.Version);
        restored.Declaration.ShouldBe(landing.Declaration);
        restored.RecordedAtUtc.ShouldBe(landing.RecordedAtUtc);
        restored.RecordedBy.ShouldBe(landing.RecordedBy);
        restored.IsSealed.ShouldBeTrue();
        restored.SealedAtUtc.ShouldBe(landing.SealedAtUtc);
    }

    [Fact]
    public void Restore_WithEmptyStream_ThrowsInvalidOperationException()
    {
        Should.Throw<InvalidOperationException>(() => LandingAggregate.Restore(_id, []));
    }

    [Fact]
    public void Restore_WithMismatchedLandingId_ThrowsInvalidOperationException()
    {
        var recorded = new LandingRecorded(
            LandingId.FromGuid(Guid.NewGuid()),
            "KM Sinar",
            "REG-001",
            "Budi",
            "571",
            _now,
            _now,
            "officer-1");

        Should.Throw<InvalidOperationException>(() => LandingAggregate.Restore(_id, [recorded]));
    }

    [Fact]
    public void Restore_WithCorrectedBeforeRecorded_ThrowsInvalidOperationException()
    {
        var corrected = new LandingCorrected(_id, "KM Baru", "REG-002", "Andi", "712", _now, _later, "officer-2");

        Should.Throw<InvalidOperationException>(() => LandingAggregate.Restore(_id, [corrected]));
    }

    [Fact]
    public void Restore_WithSealedBeforeRecorded_ThrowsInvalidOperationException()
    {
        var sealedEvent = new LandingSealed(_id, _later, "auctioneer-1");

        Should.Throw<InvalidOperationException>(() => LandingAggregate.Restore(_id, [sealedEvent]));
    }

    [Fact]
    public void Restore_WithUnknownEventType_ThrowsInvalidOperationException()
    {
        var landing = RecordedLanding();
        var events = new List<IDomainEvent> { landing.DomainEvents[0], new UnknownLandingEvent() };

        Should.Throw<InvalidOperationException>(() => LandingAggregate.Restore(_id, events));
    }

    [Fact]
    public void Restore_WithUnsupportedStoredCatchZone_ThrowsInvalidOperationException()
    {
        var recorded = new LandingRecorded(_id, "KM Sinar", "REG-001", "Budi", "999", _now, _now, "officer-1");

        Should.Throw<InvalidOperationException>(() => LandingAggregate.Restore(_id, [recorded]));
    }

    private static LandingDeclaration ValidDeclaration()
    {
        return LandingDeclaration.TryCreate("KM Sinar", "REG-001", "Budi", "571", "2026-01-02T03:00:00Z", _now).Value;
    }

    private static LandingDeclaration CorrectedDeclaration()
    {
        return LandingDeclaration.TryCreate("KM Baru", "REG-002", "Andi", "712", "2026-01-02T02:00:00Z", _now).Value;
    }

    private static LandingAggregate RecordedLanding()
    {
        return LandingAggregate.Record(_id, ValidDeclaration(), "officer-1", _now).Value;
    }

    private sealed record UnknownLandingEvent : IDomainEvent;
}
