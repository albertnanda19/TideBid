using System.Diagnostics.CodeAnalysis;
using Shouldly;
using TideBid.BuildingBlocks.Domain;
using TideBid.BuildingBlocks.Money;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Domain.Landings;
using TideBid.Landing.Domain.Lots;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-02")]
public sealed class LotAggregateTests
{
    private static readonly LotId _lotId = LotId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ab"));

    private static readonly LandingId _landingId = LandingId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ac"));

    private static readonly DateTimeOffset _createdAtUtc = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _gradedAtUtc = new(2026, 1, 2, 4, 5, 0, TimeSpan.Zero);

    [Fact]
    public void RegisterAndGrade_WithValidValues_RecordsTwoEventsAndState()
    {
        var lot = RegisterLot();

        var graded = lot.AssignGrade(LotGrade.GradeA, " officer-1 ", _gradedAtUtc);

        graded.IsSuccess.ShouldBeTrue();
        lot.DomainEvents.Count.ShouldBe(2);
        var registered = lot.DomainEvents[0].ShouldBeOfType<LotRegistered>();
        registered.LotId.ShouldBe(_lotId);
        registered.LandingId.ShouldBe(_landingId);
        registered.SpeciesCode.ShouldBe("SKJ");
        registered.WeightKg.ShouldBe(12.50m);
        registered.ReservePricePerKgRupiah.ShouldBe(30000L);
        registered.CreatedAtUtc.ShouldBe(_createdAtUtc);
        registered.CreatedBy.ShouldBe("officer-1");
        var gradedEvent = lot.DomainEvents[1].ShouldBeOfType<LotGraded>();
        gradedEvent.Grade.ShouldBe("A");
        gradedEvent.GradedAtUtc.ShouldBe(_gradedAtUtc);
        gradedEvent.GradedBy.ShouldBe("officer-1");
        lot.LandingId.ShouldBe(_landingId);
        lot.Species.ShouldBe(Species.SkipjackTuna);
        lot.Weight.Kilograms.ShouldBe(12.50m);
        lot.ReservePricePerKg.ShouldBe(Money.FromRupiah(30000L));
        lot.Grade.ShouldBe(LotGrade.GradeA);
        lot.IsGraded.ShouldBeTrue();
        lot.Version.ShouldBe(2);
    }

    [Fact]
    public void Restore_FromRegisteredAndGradedEvents_RebuildsEqualState()
    {
        var lot = RegisterLot();
        lot.AssignGrade(LotGrade.GradeB, "officer-1", _gradedAtUtc).ShouldBeOfType<Result>();
        var events = lot.DomainEvents.ToList<IDomainEvent>();

        var restored = Lot.Restore(_lotId, events);

        restored.LandingId.ShouldBe(_landingId);
        restored.Species.ShouldBe(Species.SkipjackTuna);
        restored.Weight.ShouldBe(lot.Weight);
        restored.ReservePricePerKg.ShouldBe(Money.FromRupiah(30000L));
        restored.CreatedAtUtc.ShouldBe(_createdAtUtc);
        restored.CreatedBy.ShouldBe("officer-1");
        restored.Grade.ShouldBe(LotGrade.GradeB);
        restored.GradedAtUtc.ShouldBe(_gradedAtUtc);
        restored.GradedBy.ShouldBe("officer-1");
        restored.Version.ShouldBe(2);
    }

    [Fact]
    public void AssignGrade_WhenAlreadyGraded_ReturnsAlreadyGradedConflict()
    {
        var lot = RegisterLot();
        lot.AssignGrade(LotGrade.GradeA, "officer-1", _gradedAtUtc);

        var second = lot.AssignGrade(LotGrade.GradeC, "officer-2", _gradedAtUtc);

        second.IsFailure.ShouldBeTrue();
        second.Errors[0].Code.ShouldBe(LotErrorCodes.AlreadyGraded);
        second.Errors[0].Type.ShouldBe(ErrorType.Conflict);
        lot.DomainEvents.Count.ShouldBe(2);
    }

    [Fact]
    public void AssignGrade_WithMissingGrader_ReturnsCreatedByRequired()
    {
        var lot = RegisterLot();

        var result = lot.AssignGrade(LotGrade.GradeA, " ", _gradedAtUtc);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.CreatedByRequired);
    }

    [Fact]
    public void Register_WithEmptyLotId_ReturnsIdRequired()
    {
        var result = RegisterWith(LotId.Empty, _landingId, "officer-1");

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.IdRequired);
    }

    [Fact]
    public void Register_WithEmptyLandingId_ReturnsLandingIdRequired()
    {
        var result = RegisterWith(_lotId, LandingId.Empty, "officer-1");

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.LandingIdRequired);
    }

    [Fact]
    public void Register_WithMissingCreator_ReturnsCreatedByRequired()
    {
        var result = RegisterWith(_lotId, _landingId, "");

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.CreatedByRequired);
    }

    [Fact]
    public void Restore_WithGradedEventFirst_ThrowsInvalidOperationException()
    {
        var events = new IDomainEvent[] { new LotGraded(_lotId, "A", _gradedAtUtc, "officer-1") };

        Should.Throw<InvalidOperationException>(() => Lot.Restore(_lotId, events));
    }

    [Fact]
    public void Restore_WithDuplicateRegisteredEvent_ThrowsInvalidOperationException()
    {
        var valid = RegisterLot();
        var registered = valid.DomainEvents[0];
        var events = new[] { registered, registered };

        Should.Throw<InvalidOperationException>(() => Lot.Restore(_lotId, events));
    }

    [Fact]
    public void Restore_WithEmptyStream_ThrowsInvalidOperationException()
    {
        Should.Throw<InvalidOperationException>(() => Lot.Restore(_lotId, []));
    }

    private static Lot RegisterLot()
    {
        var declaration = LotDeclaration.TryCreate("SKJ", "A", 12.50m, 30000L).Value;
        var result = Lot.Register(_lotId, _landingId, declaration.Species, declaration.Weight, declaration.ReservePricePerKg, " officer-1 ", _createdAtUtc);
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }

    private static Result<Lot> RegisterWith(LotId lotId, LandingId landingId, string createdBy)
    {
        var declaration = LotDeclaration.TryCreate("SKJ", "A", 12.50m, 30000L).Value;
        return Lot.Register(lotId, landingId, declaration.Species, declaration.Weight, declaration.ReservePricePerKg, createdBy, _createdAtUtc);
    }
}
