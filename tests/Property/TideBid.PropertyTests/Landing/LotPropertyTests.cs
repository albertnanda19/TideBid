using System.Diagnostics.CodeAnalysis;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using TideBid.BuildingBlocks.Domain;
using TideBid.BuildingBlocks.Money;
using TideBid.Landing.Domain.Lots;

namespace TideBid.PropertyTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-02")]
public sealed class LotPropertyTests
{
    private static readonly LotId _lotId = LotId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ab"));

    private static readonly TideBid.Landing.Domain.Landings.LandingId _landingId = TideBid.Landing.Domain.Landings.LandingId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ac"));

    private static readonly DateTimeOffset _now = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    [Property(MaxTest = 500)]
    public bool WeightTryCreate_AnyDecimal_SucceedsExactlyWithinBoundsAndScale(decimal kilograms)
    {
        bool expected = kilograms > 0m
            && kilograms <= Weight.MaxKilograms
            && decimal.Round(kilograms, 2) == kilograms;
        var result = Weight.TryCreate(kilograms);
        if (result.IsSuccess != expected)
        {
            return false;
        }

        if (expected)
        {
            return result.Value.Kilograms == kilograms;
        }

        string expectedCode = kilograms <= 0m
            ? LotErrorCodes.WeightNotPositive
            : kilograms > Weight.MaxKilograms
                ? LotErrorCodes.WeightTooLarge
                : LotErrorCodes.WeightInvalidScale;
        return result.Errors.Count == 1 && result.Errors[0].Code == expectedCode;
    }

    [Property(MaxTest = 500)]
    public bool LotDeclaration_AnyLong_ReservePriceSucceedsExactlyWithinBounds(long reservePricePerKgRupiah)
    {
        bool expected = reservePricePerKgRupiah > 0L
            && reservePricePerKgRupiah <= LotDeclaration.MaxReservePricePerKgRupiah;
        var result = LotDeclaration.TryCreate("SKJ", "A", 1m, reservePricePerKgRupiah);
        if (result.IsSuccess != expected)
        {
            return false;
        }

        if (expected)
        {
            return result.Value.ReservePricePerKg.AmountRupiah == reservePricePerKgRupiah;
        }

        string expectedCode = reservePricePerKgRupiah <= 0L
            ? LotErrorCodes.ReservePriceNotPositive
            : LotErrorCodes.ReservePriceTooLarge;
        return result.Errors.Count == 1 && result.Errors[0].Code == expectedCode;
    }

    [Property(MaxTest = 500, Arbitrary = new Type[] { typeof(LotPropertyArbitrary) })]
    public bool Replay_ValidLot_StateEqualsRestoredState(Species species, LotGrade grade, Weight weight, long reservePricePerKgRupiah)
    {
        var registered = Lot.Register(_lotId, _landingId, species, weight, Money.FromRupiah(reservePricePerKgRupiah), "officer-1", _now);
        if (registered.IsFailure)
        {
            return false;
        }

        var lot = registered.Value;
        var graded = lot.AssignGrade(grade, "officer-1", _now);
        if (graded.IsFailure)
        {
            return false;
        }

        var events = lot.DomainEvents.ToList<IDomainEvent>();
        var restored = Lot.Restore(_lotId, events);
        return restored.LandingId == lot.LandingId
            && restored.Species.Equals(lot.Species)
            && restored.Weight.Equals(lot.Weight)
            && restored.ReservePricePerKg.Equals(lot.ReservePricePerKg)
            && restored.Grade.Equals(lot.Grade)
            && restored.CreatedAtUtc == lot.CreatedAtUtc
            && restored.CreatedBy == lot.CreatedBy
            && restored.Version == lot.Version;
    }
}

[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "FsCheck arbitrary registration requires a discoverable public type in the test assembly.")]
public static class LotPropertyArbitrary
{
    public static Arbitrary<Species> Species() => Arb.From(Gen.Elements(TideBid.Landing.Domain.Lots.Species.All.ToArray()));

    public static Arbitrary<LotGrade> LotGrade() => Arb.From(Gen.Elements(TideBid.Landing.Domain.Lots.LotGrade.All.ToArray()));

    public static Arbitrary<Weight> Weight() =>
        Arb.From(Gen.Choose(1, 1_000_000).Select(cents => TideBid.Landing.Domain.Lots.Weight.TryCreate(cents / 100m).Value));

    public static Arbitrary<long> ReservePrice() =>
        Arb.From(Gen.Choose(1, 10_000_000).Select(value => (long)value));
}
