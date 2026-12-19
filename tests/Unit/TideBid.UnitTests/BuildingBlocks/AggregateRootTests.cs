using System.Diagnostics.CodeAnalysis;
using Shouldly;
using TideBid.BuildingBlocks.Domain;

namespace TideBid.UnitTests.BuildingBlocks;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "BuildingBlocks")]
public sealed class AggregateRootTests
{
    [Fact]
    public void Constructor_WithId_ExposesIdAndNoEvents()
    {
        var id = WidgetId.Create(TimeProvider.System);

        var widget = new Widget(id);

        widget.Id.ShouldBe(id);
        widget.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void Constructor_WhenIdIsEmpty_ThrowsArgumentException()
    {
        Should.Throw<ArgumentException>(() => new Widget(WidgetId.Empty));
    }

    [Fact]
    public void Rename_AddsDomainEvent()
    {
        var widget = new Widget(WidgetId.Create(TimeProvider.System));

        widget.Rename("New name");

        widget.DomainEvents.Count.ShouldBe(1);
        widget.DomainEvents[0].ShouldBeOfType<WidgetRenamed>();
    }

    [Fact]
    public void ClearDomainEvents_RemovesRecordedEvents()
    {
        var widget = new Widget(WidgetId.Create(TimeProvider.System));
        widget.Rename("New name");

        widget.ClearDomainEvents();

        widget.DomainEvents.ShouldBeEmpty();
    }

    private sealed record WidgetRenamed(string Name) : IDomainEvent;

    private sealed class Widget : AggregateRoot<WidgetId>
    {
        public Widget(WidgetId id)
            : base(id)
        {
        }

        public void Rename(string name) => AddDomainEvent(new WidgetRenamed(name));
    }
}
