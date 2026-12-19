using TideBid.BuildingBlocks.Contracts.Events;

namespace TideBid.UnitTests.BuildingBlocks.V1;

internal sealed record WidgetCreated : IntegrationEvent
{
    public WidgetCreated(TimeProvider timeProvider, string name)
        : base(timeProvider)
    {
        Name = name;
    }

    public string Name { get; init; }
}
