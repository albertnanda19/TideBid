using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Time.Testing;
using Shouldly;
using TideBid.Auction.Domain.Sessions;
using TideBid.BuildingBlocks.Money;
using TideBid.BuildingBlocks.Results;

namespace TideBid.UnitTests.Auction;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Auction")]
[Trait("Requirement", "FR-03")]
public sealed class AuctionSessionTests
{
    private static readonly AuctionSessionId _sessionId = AuctionSessionId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ad"));

    private static readonly Guid _lotId1 = Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ae");

    private static readonly Guid _lotId2 = Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890af");

    private static readonly DateTimeOffset _now = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Compose_WithValidLots_PreservesOrderSnapshotsAndComposer()
    {
        var timeProvider = new FakeTimeProvider(_now);
        var lots = new[]
        {
            new AuctionSessionLotInput(_lotId1, 30000L, 50000L, 5000L),
            new AuctionSessionLotInput(_lotId2, 45000L, 90000L, 10000L),
        };

        var result = AuctionSession.Compose(_sessionId, lots, 1500, " auctioneer-1 ", timeProvider);

        result.IsSuccess.ShouldBeTrue();
        var session = result.Value;
        session.Id.ShouldBe(_sessionId);
        session.Lots.Count.ShouldBe(2);
        session.Lots[0].LotId.ShouldBe(_lotId1);
        session.Lots[0].ReservePricePerKg.ShouldBe(Money.FromRupiah(30000L));
        session.Lots[0].StartingPricePerKg.ShouldBe(Money.FromRupiah(50000L));
        session.Lots[0].PriceStepPerKg.ShouldBe(Money.FromRupiah(5000L));
        session.Lots[1].LotId.ShouldBe(_lotId2);
        session.Lots[1].ReservePricePerKg.ShouldBe(Money.FromRupiah(45000L));
        session.Lots[1].StartingPricePerKg.ShouldBe(Money.FromRupiah(90000L));
        session.Lots[1].PriceStepPerKg.ShouldBe(Money.FromRupiah(10000L));
        session.TickInterval.ShouldBe(TimeSpan.FromMilliseconds(1500));
        session.ComposedBy.ShouldBe("auctioneer-1");
        session.ComposedAtUtc.ShouldBe(_now);
        session.IsActive.ShouldBeTrue();
        session.IsCancelled.ShouldBeFalse();
        session.CancelledBy.ShouldBeNull();
        session.CancelledAtUtc.ShouldBeNull();
    }

    [Fact]
    public void Compose_WithSingleLot_Succeeds()
    {
        var result = ComposeWith([ValidLot(_lotId1)]);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Lots.Count.ShouldBe(1);
    }

    [Fact]
    public void Compose_WithHundredLots_Succeeds()
    {
        var lots = Enumerable.Range(1, 100)
            .Select(index => ValidLot(Guid.Parse($"01890f3a-7c2d-7e1a-9b3c-{index:D12}")))
            .ToArray();

        var result = ComposeWith(lots);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Lots.Count.ShouldBe(100);
    }

    [Fact]
    public void Compose_With101Lots_ReturnsTooManyLots()
    {
        var lots = Enumerable.Range(1, 101)
            .Select(index => ValidLot(Guid.Parse($"01890f3a-7c2d-7e1a-9b3c-{index:D12}")))
            .ToArray();

        var result = ComposeWith(lots);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.TooManyLots]);
    }

    [Fact]
    public void Compose_WithEmptyLots_ReturnsLotsRequired()
    {
        var result = ComposeWith([]);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.LotsRequired]);
    }

    [Fact]
    public void Compose_WithNullLots_ReturnsLotsRequired()
    {
        var result = ComposeWith(null);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.LotsRequired]);
    }

    [Fact]
    public void Compose_WithDuplicateLotId_ReturnsDuplicateLotId()
    {
        var result = ComposeWith([ValidLot(_lotId1), ValidLot(_lotId1)]);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.DuplicateLotId]);
    }

    [Fact]
    public void Compose_WithEmptyLotId_ReturnsLotIdRequired()
    {
        var result = ComposeWith([ValidLot(Guid.Empty)]);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.LotIdRequired]);
    }

    [Fact]
    public void Compose_WithEmptySessionId_ReturnsIdRequired()
    {
        var result = AuctionSession.Compose(
            AuctionSessionId.Empty,
            [ValidLot(_lotId1)],
            1000,
            "auctioneer-1",
            new FakeTimeProvider(_now));

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.IdRequired]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Compose_WithMissingComposer_ReturnsComposedByRequired(string? composedBy)
    {
        var result = AuctionSession.Compose(
            _sessionId,
            [ValidLot(_lotId1)],
            1000,
            composedBy,
            new FakeTimeProvider(_now));

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.ComposedByRequired]);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1000L)]
    public void Compose_WithNonPositiveReservePrice_ReturnsReservePriceNotPositive(long reservePrice)
    {
        var result = ComposeWith([new AuctionSessionLotInput(_lotId1, reservePrice, 50000L, 5000L)]);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.ReservePriceNotPositive]);
    }

    [Fact]
    public void Compose_WithReservePriceOfOneRupiah_Succeeds()
    {
        var result = ComposeWith([new AuctionSessionLotInput(_lotId1, 1L, 2L, 1L)]);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Lots[0].ReservePricePerKg.ShouldBe(Money.FromRupiah(1L));
    }

    [Fact]
    public void Compose_WithStartingPriceEqualToReservePrice_ReturnsStartingPriceNotAboveReservePrice()
    {
        var result = ComposeWith([new AuctionSessionLotInput(_lotId1, 30000L, 30000L, 1L)]);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe(
        [
            AuctionSessionErrorCodes.StartingPriceNotAboveReservePrice,
            AuctionSessionErrorCodes.PriceStepTooLarge,
        ]);
    }

    [Fact]
    public void Compose_WithStartingPriceBelowReservePrice_ReturnsStartingPriceNotAboveReservePrice()
    {
        var result = ComposeWith([new AuctionSessionLotInput(_lotId1, 30000L, 29999L, 1L)]);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldContain(AuctionSessionErrorCodes.StartingPriceNotAboveReservePrice);
    }

    [Fact]
    public void Compose_WithMaximumStartingPriceAndStepEqualToAvailableDrop_Succeeds()
    {
        var result = ComposeWith([new AuctionSessionLotInput(_lotId1, 1000L, 20000000L, 19999000L)]);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Lots[0].StartingPricePerKg.ShouldBe(Money.FromRupiah(20000000L));
        result.Value.Lots[0].PriceStepPerKg.ShouldBe(Money.FromRupiah(19999000L));
    }

    [Fact]
    public void Compose_WithStartingPriceAboveMaximum_ReturnsStartingPriceTooLarge()
    {
        var result = ComposeWith([new AuctionSessionLotInput(_lotId1, 1000L, 20000001L, 1L)]);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.StartingPriceTooLarge]);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-500L)]
    public void Compose_WithNonPositivePriceStep_ReturnsPriceStepNotPositive(long priceStep)
    {
        var result = ComposeWith([new AuctionSessionLotInput(_lotId1, 30000L, 50000L, priceStep)]);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.PriceStepNotPositive]);
    }

    [Fact]
    public void Compose_WithPriceStepAboveAvailableDrop_ReturnsPriceStepTooLarge()
    {
        var result = ComposeWith([new AuctionSessionLotInput(_lotId1, 30000L, 50000L, 20001L)]);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.PriceStepTooLarge]);
    }

    [Fact]
    public void Compose_WithPriceStepEqualToAvailableDrop_Succeeds()
    {
        var result = ComposeWith([new AuctionSessionLotInput(_lotId1, 30000L, 50000L, 20000L)]);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Lots[0].PriceStepPerKg.ShouldBe(Money.FromRupiah(20000L));
    }

    [Theory]
    [InlineData(99, AuctionSessionErrorCodes.TickIntervalTooSmall)]
    [InlineData(0, AuctionSessionErrorCodes.TickIntervalTooSmall)]
    [InlineData(-250, AuctionSessionErrorCodes.TickIntervalTooSmall)]
    [InlineData(5001, AuctionSessionErrorCodes.TickIntervalTooLarge)]
    public void Compose_WithTickIntervalOutsideBounds_ReturnsTickIntervalError(int tickIntervalMilliseconds, string expectedCode)
    {
        var result = ComposeWith([ValidLot(_lotId1)], tickIntervalMilliseconds);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([expectedCode]);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(5000)]
    public void Compose_WithTickIntervalAtBounds_Succeeds(int tickIntervalMilliseconds)
    {
        var result = ComposeWith([ValidLot(_lotId1)], tickIntervalMilliseconds);

        result.IsSuccess.ShouldBeTrue();
        result.Value.TickInterval.ShouldBe(TimeSpan.FromMilliseconds(tickIntervalMilliseconds));
    }

    [Fact]
    public void Compose_WithAllFieldsInvalid_ReturnsAllErrorsAtOnce()
    {
        var result = AuctionSession.Compose(
            AuctionSessionId.Empty,
            [new AuctionSessionLotInput(Guid.Empty, 0L, 0L, 0L)],
            99,
            null,
            new FakeTimeProvider(_now));

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe(
        [
            AuctionSessionErrorCodes.IdRequired,
            AuctionSessionErrorCodes.ComposedByRequired,
            AuctionSessionErrorCodes.TickIntervalTooSmall,
            AuctionSessionErrorCodes.LotIdRequired,
            AuctionSessionErrorCodes.ReservePriceNotPositive,
            AuctionSessionErrorCodes.StartingPriceNotAboveReservePrice,
            AuctionSessionErrorCodes.PriceStepNotPositive,
        ]);
        result.Errors[0].Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void Compose_WhenInputListIsMutated_SessionKeepsOriginalLots()
    {
        var lots = new List<AuctionSessionLotInput> { ValidLot(_lotId1) };
        var result = ComposeWith(lots);
        result.IsSuccess.ShouldBeTrue();

        lots[0] = ValidLot(_lotId2);
        lots.Clear();

        result.Value.Lots.Count.ShouldBe(1);
        result.Value.Lots[0].LotId.ShouldBe(_lotId1);
    }

    [Fact]
    public void Cancel_WithValidCanceller_MarksSessionCancelledWithActorAndTime()
    {
        var timeProvider = new FakeTimeProvider(_now);
        var session = ComposeWith([ValidLot(_lotId1)], timeProvider: timeProvider).Value;
        timeProvider.Advance(TimeSpan.FromHours(1));

        var result = session.Cancel(" auctioneer-2 ", timeProvider);

        result.IsSuccess.ShouldBeTrue();
        session.IsCancelled.ShouldBeTrue();
        session.IsActive.ShouldBeFalse();
        session.CancelledBy.ShouldBe("auctioneer-2");
        session.CancelledAtUtc.ShouldBe(_now.AddHours(1));
    }

    [Fact]
    public void Cancel_WhenAlreadyCancelled_ReturnsAlreadyCancelledConflict()
    {
        var timeProvider = new FakeTimeProvider(_now);
        var session = ComposeWith([ValidLot(_lotId1)], timeProvider: timeProvider).Value;
        session.Cancel("auctioneer-1", timeProvider).ShouldBeOfType<Result>();

        var second = session.Cancel("auctioneer-2", timeProvider);

        second.IsFailure.ShouldBeTrue();
        second.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.AlreadyCancelled]);
        second.Errors[0].Type.ShouldBe(ErrorType.Conflict);
        session.CancelledBy.ShouldBe("auctioneer-1");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Cancel_WithMissingCanceller_ReturnsCancelledByRequiredAndStaysActive(string? cancelledBy)
    {
        var session = ComposeWith([ValidLot(_lotId1)]).Value;

        var result = session.Cancel(cancelledBy, new FakeTimeProvider(_now));

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.CancelledByRequired]);
        session.IsActive.ShouldBeTrue();
        session.IsCancelled.ShouldBeFalse();
    }

    [Fact]
    public void Restore_WithActiveState_PreservesStoredFields()
    {
        var session = AuctionSession.Restore(
            _sessionId,
            [new SessionLot(_lotId1, Money.FromRupiah(30000L), Money.FromRupiah(50000L), Money.FromRupiah(5000L))],
            TimeSpan.FromMilliseconds(1500),
            "auctioneer-1",
            _now,
            false,
            null,
            null);

        session.Id.ShouldBe(_sessionId);
        session.Lots[0].LotId.ShouldBe(_lotId1);
        session.TickInterval.ShouldBe(TimeSpan.FromMilliseconds(1500));
        session.ComposedBy.ShouldBe("auctioneer-1");
        session.ComposedAtUtc.ShouldBe(_now);
        session.IsActive.ShouldBeTrue();
        session.CancelledBy.ShouldBeNull();
    }

    [Fact]
    public void Restore_WithCancelledState_PreservesCancellationAndRejectsSecondCancel()
    {
        var cancelledAt = _now.AddHours(2);
        var session = AuctionSession.Restore(
            _sessionId,
            [new SessionLot(_lotId1, Money.FromRupiah(30000L), Money.FromRupiah(50000L), Money.FromRupiah(5000L))],
            TimeSpan.FromMilliseconds(1500),
            "auctioneer-1",
            _now,
            true,
            "auctioneer-2",
            cancelledAt);

        session.IsCancelled.ShouldBeTrue();
        session.CancelledBy.ShouldBe("auctioneer-2");
        session.CancelledAtUtc.ShouldBe(cancelledAt);

        var second = session.Cancel("auctioneer-3", new FakeTimeProvider(_now));

        second.IsFailure.ShouldBeTrue();
        second.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.AlreadyCancelled]);
    }

    private static AuctionSessionLotInput ValidLot(Guid lotId) => new(lotId, 30000L, 50000L, 5000L);

    private static Result<AuctionSession> ComposeWith(
        IReadOnlyList<AuctionSessionLotInput>? lots,
        int tickIntervalMilliseconds = 1000,
        string? composedBy = "auctioneer-1",
        FakeTimeProvider? timeProvider = null)
    {
        return AuctionSession.Compose(
            _sessionId,
            lots,
            tickIntervalMilliseconds,
            composedBy,
            timeProvider ?? new FakeTimeProvider(_now));
    }
}
