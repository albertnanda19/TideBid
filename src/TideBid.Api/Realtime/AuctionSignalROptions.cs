namespace TideBid.Api.Realtime;

internal sealed class AuctionSignalROptions
{
    public const string SectionName = "SignalR";

    public int MaxConnectionsPerUser { get; set; } = 5;
}
