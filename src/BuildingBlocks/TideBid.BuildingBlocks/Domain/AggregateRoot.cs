using TideBid.BuildingBlocks.StronglyTypedIds;

namespace TideBid.BuildingBlocks.Domain;

public abstract class AggregateRoot<TId>
    where TId : struct, IStronglyTypedId<TId>
{
    private readonly List<IDomainEvent> _domainEvents = [];

    protected AggregateRoot(TId id)
    {
        if (id.Value == Guid.Empty)
        {
            throw new ArgumentException("Aggregate id cannot be empty.", nameof(id));
        }

        Id = id;
    }

    public TId Id { get; }

    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents;

    protected void AddDomainEvent(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        _domainEvents.Add(domainEvent);
    }

    public void ClearDomainEvents() => _domainEvents.Clear();
}
