using JasperFx;
using Marten;
using TideBid.BuildingBlocks.Domain;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Domain.Landings;
using LandingAggregate = TideBid.Landing.Domain.Landings.Landing;

namespace TideBid.Landing.Infrastructure;

public sealed class MartenLandingRepository : ILandingRepository
{
    private readonly IDocumentSession _session;

    public MartenLandingRepository(IDocumentSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
    }

    public async Task<LandingAggregate?> LoadAsync(LandingId id, CancellationToken cancellationToken = default)
    {
        var stream = await _session.Events
            .FetchStreamAsync(id.Value, token: cancellationToken)
            .ConfigureAwait(false);
        if (stream.Count == 0)
        {
            return null;
        }

        var domainEvents = stream.Select(streamEvent => (IDomainEvent)streamEvent.Data).ToList();
        return LandingAggregate.Restore(id, domainEvents);
    }

    public async Task<Result<long>> AppendAsync(
        LandingId id,
        long expectedVersion,
        IReadOnlyList<IDomainEvent> events,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(events);
        if (events.Count == 0)
        {
            return Result<long>.Success(expectedVersion);
        }

        long expectedAfter = expectedVersion + events.Count;
        _session.Events.Append(id.Value, expectedAfter, events);
        try
        {
            await _session.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        } catch (ConcurrencyException)
        {
            return Result<long>.Failure(Error.Conflict(
                LandingErrorCodes.VersionConflict,
                "The landing was changed after the expected version."));
        }

        return Result<long>.Success(expectedAfter);
    }
}
