namespace TideBid.BuildingBlocks.Contracts.Events;

public abstract record IntegrationEvent : IIntegrationEvent
{
    protected IntegrationEvent()
        : this(TimeProvider.System)
    {
    }

    protected IntegrationEvent(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        OccurredAt = timeProvider.GetUtcNow();
        EventId = Guid.CreateVersion7(OccurredAt);
    }

    public Guid EventId { get; init; }

    public DateTimeOffset OccurredAt { get; init; }
}
