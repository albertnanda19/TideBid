using System.Collections.Concurrent;
using TideBid.Auction.Contracts.V1;

namespace TideBid.IntegrationTests.Auction;

public static class AuctionSessionEventRecorder
{
    private static readonly ConcurrentDictionary<Guid, int> _composedCounts = [];

    private static readonly ConcurrentDictionary<Guid, int> _cancelledCounts = [];

    public static void RecordComposed(AuctionSessionComposed message)
    {
        ArgumentNullException.ThrowIfNull(message);
        _composedCounts.AddOrUpdate(message.AuctionSessionId, 1, (key, count) => count + 1);
    }

    public static void RecordCancelled(AuctionSessionCancelled message)
    {
        ArgumentNullException.ThrowIfNull(message);
        _cancelledCounts.AddOrUpdate(message.AuctionSessionId, 1, (key, count) => count + 1);
    }

    public static int ComposedCount(Guid sessionId) =>
        _composedCounts.TryGetValue(sessionId, out int count) ? count : 0;

    public static int CancelledCount(Guid sessionId) =>
        _cancelledCounts.TryGetValue(sessionId, out int count) ? count : 0;
}

public static class AuctionSessionComposedConsumer
{
    public static Task Handle(AuctionSessionComposed message)
    {
        ArgumentNullException.ThrowIfNull(message);
        AuctionSessionEventRecorder.RecordComposed(message);
        return Task.CompletedTask;
    }
}

public static class AuctionSessionCancelledConsumer
{
    public static Task Handle(AuctionSessionCancelled message)
    {
        ArgumentNullException.ThrowIfNull(message);
        AuctionSessionEventRecorder.RecordCancelled(message);
        return Task.CompletedTask;
    }
}
