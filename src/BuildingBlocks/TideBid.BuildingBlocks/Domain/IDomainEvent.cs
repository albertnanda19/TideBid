using System.Diagnostics.CodeAnalysis;

namespace TideBid.BuildingBlocks.Domain;

[SuppressMessage("Design", "CA1040:Avoid empty interfaces", Justification = "IDomainEvent is a deliberate marker for events recorded by aggregates.")]
public interface IDomainEvent
{
}
