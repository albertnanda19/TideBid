using System.Diagnostics.CodeAnalysis;
using Shouldly;
using TideBid.Auction.Contracts.Sessions;
using TideBid.Auction.Contracts.V1;
using TideBid.BuildingBlocks.Contracts.Events;

namespace TideBid.UnitTests.Auction;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Auction")]
[Trait("Requirement", "FR-03")]
public sealed class AuctionContractTests
{
    private static readonly Guid _sessionId = Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ad");

    private static readonly Guid _lotId1 = Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ae");

    private static readonly Guid _lotId2 = Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890af");

    [Fact]
    public void AuctionSessionComposed_CarriesSessionIdAndOrderedLotIds()
    {
        var composed = new AuctionSessionComposed(_sessionId, [_lotId1, _lotId2]);

        composed.ShouldBeAssignableTo<IIntegrationEvent>();
        composed.AuctionSessionId.ShouldBe(_sessionId);
        composed.LotIds.ShouldBe([_lotId1, _lotId2]);
        composed.EventId.ShouldNotBe(Guid.Empty);
        composed.OccurredAt.ShouldNotBe(default);
    }

    [Fact]
    public void AuctionSessionCancelled_CarriesSessionIdAndOrderedLotIds()
    {
        var cancelled = new AuctionSessionCancelled(_sessionId, [_lotId2, _lotId1]);

        cancelled.ShouldBeAssignableTo<IIntegrationEvent>();
        cancelled.AuctionSessionId.ShouldBe(_sessionId);
        cancelled.LotIds.ShouldBe([_lotId2, _lotId1]);
        cancelled.EventId.ShouldNotBe(Guid.Empty);
        cancelled.OccurredAt.ShouldNotBe(default);
    }

    [Fact]
    public void ComposeCommand_WithLotsAndTick_CarriesPrimitiveValues()
    {
        var command = new ComposeAuctionSessionCommand(
        [
            new AuctionSessionLotRequest(_lotId1, 50000L, 5000L),
        ], 1500, "auctioneer-1");

        command.Lots.Count.ShouldBe(1);
        command.Lots[0].LotId.ShouldBe(_lotId1);
        command.Lots[0].StartingPricePerKgRupiah.ShouldBe(50000L);
        command.Lots[0].PriceStepPerKgRupiah.ShouldBe(5000L);
        command.TickIntervalMilliseconds.ShouldBe(1500);
        command.ComposedBy.ShouldBe("auctioneer-1");
    }

    [Fact]
    public void AuctionSessionLotRequest_ExposesOnlyLotIdStartingPriceAndPriceStep()
    {
        typeof(AuctionSessionLotRequest).GetProperties()
            .Select(property => property.Name)
            .ShouldBe(["LotId", "StartingPricePerKgRupiah", "PriceStepPerKgRupiah"]);
    }

    [Fact]
    public void AuctionSessionLotResponse_CarriesReservePriceSnapshot()
    {
        var response = new AuctionSessionLotResponse(_lotId1, 30000L, 50000L, 5000L);

        response.LotId.ShouldBe(_lotId1);
        response.ReservePricePerKgRupiah.ShouldBe(30000L);
        response.StartingPricePerKgRupiah.ShouldBe(50000L);
        response.PriceStepPerKgRupiah.ShouldBe(5000L);
    }
}
