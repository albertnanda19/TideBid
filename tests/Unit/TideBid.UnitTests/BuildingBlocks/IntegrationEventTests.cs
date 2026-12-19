using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Time.Testing;
using Shouldly;
using TideBid.BuildingBlocks.Contracts.Events;
using TideBid.UnitTests.BuildingBlocks.V1;

namespace TideBid.UnitTests.BuildingBlocks;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "BuildingBlocks")]
public sealed class IntegrationEventTests
{
    [Fact]
    public void Constructor_WithFakeTimeProvider_SetsOccurredAtAndVersion7EventId()
    {
        var now = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var timeProvider = new FakeTimeProvider(now);

        var integrationEvent = new WidgetCreated(timeProvider, "Sample");

        integrationEvent.OccurredAt.ShouldBe(now);
        integrationEvent.EventId.ShouldNotBe(Guid.Empty);
        integrationEvent.EventId.ToString()[14].ShouldBe('7');
        integrationEvent.Name.ShouldBe("Sample");
    }

    [Fact]
    public void Constructor_WithNullTimeProvider_ThrowsArgumentNullException()
    {
        Should.Throw<ArgumentNullException>(() => new WidgetCreated(null!, "Sample"));
    }
}
