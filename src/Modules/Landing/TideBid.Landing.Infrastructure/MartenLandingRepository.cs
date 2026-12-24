using JasperFx;
using JasperFx.Events;
using Marten;
using Npgsql;
using TideBid.BuildingBlocks.Domain;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Domain.Landings;
using LandingAggregate = TideBid.Landing.Domain.Landings.Landing;

namespace TideBid.Landing.Infrastructure;

public sealed class MartenLandingRepository : ILandingRepository
{
    private const string UniqueViolationSqlState = "23505";

    private readonly IDocumentStore _store;

    public MartenLandingRepository(IDocumentStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    public async Task<LandingAggregate?> LoadAsync(LandingId id, CancellationToken cancellationToken = default)
    {
        using var session = _store.LightweightSession();
        var stream = await session.Events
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
        using var session = _store.LightweightSession();
        session.Events.Append(id.Value, expectedAfter, events);
        try
        {
            await session.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        } catch (Exception exception) when (IsVersionConflict(exception))
        {
            return Result<long>.Failure(Error.Conflict(
                LandingErrorCodes.VersionConflict,
                "The landing was changed after the expected version."));
        }

        return Result<long>.Success(expectedAfter);
    }

    internal static bool IsVersionConflict(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        var pending = new Stack<Exception>();
        pending.Push(exception);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (current is ConcurrencyException || current is ExistingStreamIdCollisionException)
            {
                return true;
            }

            if (current is PostgresException postgresException
                && string.Equals(postgresException.SqlState, UniqueViolationSqlState, StringComparison.Ordinal))
            {
                return true;
            }

            if (current.InnerException is not null)
            {
                pending.Push(current.InnerException);
            }

            if (current is AggregateException aggregate)
            {
                foreach (var inner in aggregate.InnerExceptions)
                {
                    pending.Push(inner);
                }
            }
        }

        return false;
    }
}
