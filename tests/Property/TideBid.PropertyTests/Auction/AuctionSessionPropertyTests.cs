using System.Diagnostics.CodeAnalysis;
using FsCheck;
using FsCheck.Xunit;
using TideBid.Auction.Domain.Sessions;

namespace TideBid.PropertyTests.Auction;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Auction")]
[Trait("Requirement", "FR-03")]
public sealed class AuctionSessionPropertyTests
{
    private static readonly AuctionSessionId _sessionId = AuctionSessionId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ad"));

    private static readonly Guid _lotId = Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ae");

    [Property(MaxTest = 500)]
    public bool Compose_TickInterval_SucceedsExactlyWithinBounds(int tickIntervalMilliseconds)
    {
        var result = AuctionSession.Compose(
            _sessionId,
            [new AuctionSessionLotInput(_lotId, 30000L, 50000L, 5000L)],
            tickIntervalMilliseconds,
            "auctioneer-1",
            TimeProvider.System);
        bool expected = tickIntervalMilliseconds >= AuctionSession.MinTickIntervalMilliseconds
            && tickIntervalMilliseconds <= AuctionSession.MaxTickIntervalMilliseconds;
        if (result.IsSuccess != expected)
        {
            return false;
        }

        if (expected)
        {
            return result.Value.TickInterval == TimeSpan.FromMilliseconds(tickIntervalMilliseconds);
        }

        string expectedCode = tickIntervalMilliseconds < AuctionSession.MinTickIntervalMilliseconds
            ? AuctionSessionErrorCodes.TickIntervalTooSmall
            : AuctionSessionErrorCodes.TickIntervalTooLarge;
        return result.Errors.Count == 1 && result.Errors[0].Code == expectedCode;
    }

    [Property(MaxTest = 500)]
    public bool Compose_StartingPrice_SucceedsExactlyWithinBounds(long startingPricePerKgRupiah)
    {
        var result = AuctionSession.Compose(
            _sessionId,
            [new AuctionSessionLotInput(_lotId, 1000L, startingPricePerKgRupiah, 1L)],
            1000,
            "auctioneer-1",
            TimeProvider.System);
        bool expected = startingPricePerKgRupiah > 1000L
            && startingPricePerKgRupiah <= AuctionSession.MaxStartingPricePerKgRupiah;
        if (result.IsSuccess != expected)
        {
            return false;
        }

        if (expected)
        {
            return result.Value.Lots[0].StartingPricePerKg.AmountRupiah == startingPricePerKgRupiah;
        }

        string expectedCode = startingPricePerKgRupiah <= 1000L
            ? AuctionSessionErrorCodes.StartingPriceNotAboveReservePrice
            : AuctionSessionErrorCodes.StartingPriceTooLarge;
        return result.Errors.Any(error => error.Code == expectedCode);
    }

    [Property(MaxTest = 500)]
    public bool Compose_LotIds_SucceedsExactlyWithinCountUniquenessAndNonEmpty(Guid[] lotIds)
    {
        ArgumentNullException.ThrowIfNull(lotIds);
        var lots = lotIds
            .Select(lotId => new AuctionSessionLotInput(lotId, 30000L, 50000L, 5000L))
            .ToArray();
        var result = AuctionSession.Compose(_sessionId, lots, 1000, "auctioneer-1", TimeProvider.System);
        bool expected = lotIds.Length >= 1
            && lotIds.Length <= AuctionSession.MaxLots
            && lotIds.All(lotId => lotId != Guid.Empty)
            && lotIds.Distinct().Count() == lotIds.Length;
        if (result.IsSuccess != expected)
        {
            return false;
        }

        return !expected
            || result.Value.Lots.Select(lot => lot.LotId).SequenceEqual(lotIds);
    }
}
