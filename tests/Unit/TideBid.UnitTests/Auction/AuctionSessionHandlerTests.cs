using System.Diagnostics.CodeAnalysis;
using Marten;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using TideBid.Auction.Application.CancelAuctionSession;
using TideBid.Auction.Application.ComposeAuctionSession;
using TideBid.Auction.Application.GetAuctionSession;
using TideBid.Auction.Application.Sessions;
using TideBid.Auction.Contracts.Sessions;
using TideBid.Auction.Contracts.V1;
using TideBid.Auction.Domain.Sessions;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Contracts.Lots;
using Wolverine;

namespace TideBid.UnitTests.Auction;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[SuppressMessage("Performance", "CA2012:ValueTask instances returned from method calls should always be used", Justification = "NSubstitute setup expressions discard the ValueTask returned by the substitute invocation.")]
[Trait("Category", "Auction")]
[Trait("Requirement", "FR-03")]
public sealed class AuctionSessionHandlerTests
{
    private static readonly Guid _lotId1 = Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ae");

    private static readonly Guid _lotId2 = Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890af");

    private static readonly Guid _unknownLotId = Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890b0");

    private static readonly DateTimeOffset _now = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Compose_WithKnownLots_ReturnsSessionWithServerReserveSnapshotAndPublishesEvent()
    {
        var harness = new Harness();
        harness.ReserveByLot[_lotId1] = 30000L;
        harness.ReserveByLot[_lotId2] = 45000L;
        var command = new ComposeAuctionSessionCommand(
        [
            new AuctionSessionLotRequest(_lotId1, 50000L, 5000L),
            new AuctionSessionLotRequest(_lotId2, 90000L, 10000L),
        ], 1500, "auctioneer-1");

        var result = await ComposeAuctionSessionHandler.Handle(command, harness.Session, harness.Bus, harness.TimeProvider, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Lots.Count.ShouldBe(2);
        result.Value.Lots[0].ReservePricePerKgRupiah.ShouldBe(30000L);
        result.Value.Lots[1].ReservePricePerKgRupiah.ShouldBe(45000L);
        result.Value.ComposedBy.ShouldBe("auctioneer-1");
        result.Value.TickIntervalMilliseconds.ShouldBe(1500);
        harness.Sessions.ContainsKey(result.Value.AuctionSessionId).ShouldBeTrue();
        harness.Locks.ContainsKey(_lotId1).ShouldBeTrue();
        harness.Locks.ContainsKey(_lotId2).ShouldBeTrue();
        harness.ComposedEvents.Count.ShouldBe(1);
        harness.ComposedEvents[0].AuctionSessionId.ShouldBe(result.Value.AuctionSessionId);
        harness.ComposedEvents[0].LotIds.ShouldBe([_lotId1, _lotId2]);
    }

    [Fact]
    public async Task Compose_WithUnknownLot_ReturnsLotNotFoundAndStoresNothing()
    {
        var harness = new Harness();
        harness.ReserveByLot[_lotId1] = 30000L;
        var command = new ComposeAuctionSessionCommand(
        [
            new AuctionSessionLotRequest(_lotId1, 50000L, 5000L),
            new AuctionSessionLotRequest(_unknownLotId, 50000L, 5000L),
        ], 1000, "auctioneer-1");

        var result = await ComposeAuctionSessionHandler.Handle(command, harness.Session, harness.Bus, harness.TimeProvider, TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.LotNotFound]);
        result.Errors[0].Type.ShouldBe(ErrorType.NotFound);
        harness.Sessions.ShouldBeEmpty();
        harness.Locks.ShouldBeEmpty();
        harness.ComposedEvents.ShouldBeEmpty();
    }

    [Fact]
    public async Task Compose_WhenStartingPriceDoesNotExceedServerReserve_ReturnsValidationAgainstReserve()
    {
        var harness = new Harness();
        harness.ReserveByLot[_lotId1] = 30000L;
        var command = new ComposeAuctionSessionCommand(
        [
            new AuctionSessionLotRequest(_lotId1, 30000L, 5000L),
        ], 1000, "auctioneer-1");

        var result = await ComposeAuctionSessionHandler.Handle(command, harness.Session, harness.Bus, harness.TimeProvider, TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldContain(AuctionSessionErrorCodes.StartingPriceNotAboveReservePrice);
        harness.Sessions.ShouldBeEmpty();
    }

    [Fact]
    public async Task Compose_WhenPriceStepExceedsDropToServerReserve_ReturnsPriceStepTooLarge()
    {
        var harness = new Harness();
        harness.ReserveByLot[_lotId1] = 30000L;
        var command = new ComposeAuctionSessionCommand(
        [
            new AuctionSessionLotRequest(_lotId1, 50000L, 20001L),
        ], 1000, "auctioneer-1");

        var result = await ComposeAuctionSessionHandler.Handle(command, harness.Session, harness.Bus, harness.TimeProvider, TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.PriceStepTooLarge]);
        harness.Sessions.ShouldBeEmpty();
    }

    [Fact]
    public async Task Compose_WhenLotAlreadyLocked_ReturnsConflictAndStoresNothing()
    {
        var harness = new Harness();
        harness.ReserveByLot[_lotId1] = 30000L;
        harness.Locks[_lotId1] = new AuctionLotLockDocument { Id = _lotId1, AuctionSessionId = Guid.NewGuid() };
        var command = new ComposeAuctionSessionCommand(
        [
            new AuctionSessionLotRequest(_lotId1, 50000L, 5000L),
        ], 1000, "auctioneer-1");

        var result = await ComposeAuctionSessionHandler.Handle(command, harness.Session, harness.Bus, harness.TimeProvider, TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.LotAlreadyInActiveSession]);
        result.Errors[0].Type.ShouldBe(ErrorType.Conflict);
        harness.Sessions.ShouldBeEmpty();
        harness.ComposedEvents.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(99, AuctionSessionErrorCodes.TickIntervalTooSmall)]
    [InlineData(5001, AuctionSessionErrorCodes.TickIntervalTooLarge)]
    public async Task Compose_WithTickIntervalOutsideBounds_ReturnsTickIntervalError(int tickIntervalMilliseconds, string expectedCode)
    {
        var harness = new Harness();
        harness.ReserveByLot[_lotId1] = 30000L;
        var command = new ComposeAuctionSessionCommand(
        [
            new AuctionSessionLotRequest(_lotId1, 50000L, 5000L),
        ], tickIntervalMilliseconds, "auctioneer-1");

        var result = await ComposeAuctionSessionHandler.Handle(command, harness.Session, harness.Bus, harness.TimeProvider, TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([expectedCode]);
        harness.Sessions.ShouldBeEmpty();
    }

    [Fact]
    public async Task Compose_WithDuplicateLot_ReturnsDuplicateLotId()
    {
        var harness = new Harness();
        harness.ReserveByLot[_lotId1] = 30000L;
        var command = new ComposeAuctionSessionCommand(
        [
            new AuctionSessionLotRequest(_lotId1, 50000L, 5000L),
            new AuctionSessionLotRequest(_lotId1, 50000L, 5000L),
        ], 1000, "auctioneer-1");

        var result = await ComposeAuctionSessionHandler.Handle(command, harness.Session, harness.Bus, harness.TimeProvider, TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.DuplicateLotId]);
        harness.Sessions.ShouldBeEmpty();
    }

    [Fact]
    public async Task Compose_WithEmptyLots_ReturnsLotsRequired()
    {
        var harness = new Harness();
        var command = new ComposeAuctionSessionCommand([], 1000, "auctioneer-1");

        var result = await ComposeAuctionSessionHandler.Handle(command, harness.Session, harness.Bus, harness.TimeProvider, TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.LotsRequired]);
    }

    [Fact]
    public async Task Compose_WithMissingComposer_ReturnsComposedByRequired()
    {
        var harness = new Harness();
        harness.ReserveByLot[_lotId1] = 30000L;
        var command = new ComposeAuctionSessionCommand(
        [
            new AuctionSessionLotRequest(_lotId1, 50000L, 5000L),
        ], 1000, null);

        var result = await ComposeAuctionSessionHandler.Handle(command, harness.Session, harness.Bus, harness.TimeProvider, TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.ComposedByRequired]);
    }

    [Fact]
    public async Task Cancel_WithActiveSession_CancelsReleasesLocksAndPublishesEvent()
    {
        var harness = new Harness();
        harness.ReserveByLot[_lotId1] = 30000L;
        var command = new ComposeAuctionSessionCommand(
        [
            new AuctionSessionLotRequest(_lotId1, 50000L, 5000L),
        ], 1000, "auctioneer-1");
        var composed = await ComposeAuctionSessionHandler.Handle(command, harness.Session, harness.Bus, harness.TimeProvider, TestContext.Current.CancellationToken);
        composed.IsSuccess.ShouldBeTrue();
        harness.TimeProvider.Advance(TimeSpan.FromHours(1));

        var result = await CancelAuctionSessionHandler.Handle(
            new CancelAuctionSessionCommand(composed.Value.AuctionSessionId, "auctioneer-2"),
            harness.Session,
            harness.Bus,
            harness.TimeProvider,
            TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.IsCancelled.ShouldBeTrue();
        result.Value.CancelledBy.ShouldBe("auctioneer-2");
        result.Value.CancelledAtUtc.ShouldBe(_now.AddHours(1));
        harness.Locks.ShouldBeEmpty();
        harness.Sessions[composed.Value.AuctionSessionId].IsCancelled.ShouldBeTrue();
        harness.CancelledEvents.Count.ShouldBe(1);
        harness.CancelledEvents[0].LotIds.ShouldBe([_lotId1]);
    }

    [Fact]
    public async Task Cancel_WithUnknownSession_ReturnsNotFound()
    {
        var harness = new Harness();

        var result = await CancelAuctionSessionHandler.Handle(
            new CancelAuctionSessionCommand(Guid.NewGuid(), "auctioneer-1"),
            harness.Session,
            harness.Bus,
            harness.TimeProvider,
            TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.NotFound]);
        result.Errors[0].Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public async Task Cancel_WhenAlreadyCancelled_ReturnsAlreadyCancelledConflict()
    {
        var harness = new Harness();
        var sessionId = Guid.NewGuid();
        var document = new AuctionSessionDocument
        {
            Id = sessionId,
            TickIntervalMilliseconds = 1000,
            ComposedBy = "auctioneer-1",
            ComposedAtUtc = _now,
            IsCancelled = true,
            CancelledBy = "auctioneer-1",
            CancelledAtUtc = _now,
        };
        document.Lots.Add(new AuctionSessionLotDocument
        {
            LotId = _lotId1,
            ReservePricePerKgRupiah = 30000L,
            StartingPricePerKgRupiah = 50000L,
            PriceStepPerKgRupiah = 5000L,
        });
        harness.Sessions[sessionId] = document;

        var result = await CancelAuctionSessionHandler.Handle(
            new CancelAuctionSessionCommand(sessionId, "auctioneer-2"),
            harness.Session,
            harness.Bus,
            harness.TimeProvider,
            TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.AlreadyCancelled]);
        harness.CancelledEvents.ShouldBeEmpty();
    }

    [Fact]
    public async Task Cancel_WithMissingCanceller_ReturnsValidationAndKeepsLocks()
    {
        var harness = new Harness();
        harness.ReserveByLot[_lotId1] = 30000L;
        var composed = await ComposeAuctionSessionHandler.Handle(
            new ComposeAuctionSessionCommand([new AuctionSessionLotRequest(_lotId1, 50000L, 5000L)], 1000, "auctioneer-1"),
            harness.Session,
            harness.Bus,
            harness.TimeProvider,
            TestContext.Current.CancellationToken);
        composed.IsSuccess.ShouldBeTrue();

        var result = await CancelAuctionSessionHandler.Handle(
            new CancelAuctionSessionCommand(composed.Value.AuctionSessionId, null),
            harness.Session,
            harness.Bus,
            harness.TimeProvider,
            TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.CancelledByRequired]);
        harness.Locks.ContainsKey(_lotId1).ShouldBeTrue();
        harness.CancelledEvents.ShouldBeEmpty();
    }

    [Fact]
    public async Task Get_WithKnownSession_ReturnsResponseWithSnapshot()
    {
        var harness = new Harness();
        harness.ReserveByLot[_lotId1] = 30000L;
        var composed = await ComposeAuctionSessionHandler.Handle(
            new ComposeAuctionSessionCommand([new AuctionSessionLotRequest(_lotId1, 50000L, 5000L)], 1000, "auctioneer-1"),
            harness.Session,
            harness.Bus,
            harness.TimeProvider,
            TestContext.Current.CancellationToken);
        composed.IsSuccess.ShouldBeTrue();

        var result = await GetAuctionSessionHandler.Handle(
            new GetAuctionSessionQuery(composed.Value.AuctionSessionId),
            harness.Session,
            TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.AuctionSessionId.ShouldBe(composed.Value.AuctionSessionId);
        result.Value.Lots[0].ReservePricePerKgRupiah.ShouldBe(30000L);
        result.Value.IsCancelled.ShouldBeFalse();
    }

    [Fact]
    public async Task Get_WithUnknownSession_ReturnsNotFound()
    {
        var harness = new Harness();

        var result = await GetAuctionSessionHandler.Handle(
            new GetAuctionSessionQuery(Guid.NewGuid()),
            harness.Session,
            TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.NotFound]);
    }

    [Fact]
    public async Task Get_WithEmptyId_ReturnsIdRequired()
    {
        var harness = new Harness();

        var result = await GetAuctionSessionHandler.Handle(
            new GetAuctionSessionQuery(Guid.Empty),
            harness.Session,
            TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe([AuctionSessionErrorCodes.IdRequired]);
    }

    private sealed class Harness
    {
        public Harness()
        {
            Session.LoadAsync<AuctionLotLockDocument>(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                .Returns(call => Task.FromResult<AuctionLotLockDocument?>(
                    Locks.TryGetValue(call.Arg<Guid>(), out var existingLock) ? existingLock : null));
            Session.LoadAsync<AuctionSessionDocument>(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                .Returns(call => Task.FromResult<AuctionSessionDocument?>(
                    Sessions.TryGetValue(call.Arg<Guid>(), out var existingSession) ? existingSession : null));
            Session.When(session => session.Store(Arg.Any<AuctionSessionDocument>()))
                .Do(call => Sessions[call.Arg<AuctionSessionDocument[]>()[0].Id] = call.Arg<AuctionSessionDocument[]>()[0]);
            Session.When(session => session.Store(Arg.Any<AuctionLotLockDocument>()))
                .Do(call => Locks[call.Arg<AuctionLotLockDocument[]>()[0].Id] = call.Arg<AuctionLotLockDocument[]>()[0]);
            Session.When(session => session.Insert(Arg.Any<AuctionSessionDocument>()))
                .Do(call => Sessions[call.Arg<AuctionSessionDocument[]>()[0].Id] = call.Arg<AuctionSessionDocument[]>()[0]);
            Session.When(session => session.Insert(Arg.Any<AuctionLotLockDocument>()))
                .Do(call => Locks[call.Arg<AuctionLotLockDocument[]>()[0].Id] = call.Arg<AuctionLotLockDocument[]>()[0]);
            Session.When(session => session.Delete<AuctionLotLockDocument>(Arg.Any<Guid>()))
                .Do(call => Locks.Remove(call.Arg<Guid>()));
            Bus.InvokeAsync<Result<LotResponse>>(Arg.Any<GetLotQuery>(), Arg.Any<CancellationToken>())
                .Returns(call =>
                {
                    var query = call.Arg<GetLotQuery>();
                    return Task.FromResult(ReserveByLot.TryGetValue(query.LotId, out long reservePrice)
                        ? Result<LotResponse>.Success(new LotResponse(
                            query.LotId,
                            Guid.NewGuid(),
                            "SKJ",
                            "Skipjack Tuna",
                            "Katsuwonus pelamis",
                            "A",
                            10m,
                            reservePrice,
                            2L,
                            _now))
                        : Result<LotResponse>.Failure(Error.NotFound("Lot.NotFound", "Lot was not found.")));
                });
            Bus.PublishAsync(Arg.Any<AuctionSessionComposed>())
                .Returns(call =>
                {
                    ComposedEvents.Add(call.Arg<AuctionSessionComposed>());
                    return ValueTask.CompletedTask;
                });
            Bus.PublishAsync(Arg.Any<AuctionSessionCancelled>())
                .Returns(call =>
                {
                    CancelledEvents.Add(call.Arg<AuctionSessionCancelled>());
                    return ValueTask.CompletedTask;
                });
        }

        public Dictionary<Guid, AuctionSessionDocument> Sessions { get; } = [];

        public Dictionary<Guid, AuctionLotLockDocument> Locks { get; } = [];

        public Dictionary<Guid, long> ReserveByLot { get; } = [];

        public List<AuctionSessionComposed> ComposedEvents { get; } = [];

        public List<AuctionSessionCancelled> CancelledEvents { get; } = [];

        public IDocumentSession Session { get; } = Substitute.For<IDocumentSession>();

        public IMessageBus Bus { get; } = Substitute.For<IMessageBus>();

        public FakeTimeProvider TimeProvider { get; } = new(_now);
    }
}
