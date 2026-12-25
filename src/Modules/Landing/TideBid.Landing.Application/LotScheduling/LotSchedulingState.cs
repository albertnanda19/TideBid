namespace TideBid.Landing.Application.LotScheduling;

public sealed class LotSchedulingState
{
    public Guid Id { get; set; }

    public Guid? LatestComposeSessionId { get; set; }

    public DateTimeOffset LatestComposeOccurredAtUtc { get; set; }
}
