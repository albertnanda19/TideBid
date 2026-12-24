using JasperFx;
using JasperFx.Events;
using Marten;
using Npgsql;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.Lots;
using TideBid.Landing.Domain.Lots;
using LandingAggregate = TideBid.Landing.Domain.Landings.Landing;

namespace TideBid.Landing.Infrastructure;

public sealed class MartenLotRepository : ILotRepository
{
    private const string UniqueViolationSqlState = "23505";

    private readonly IDocumentStore _store;

    public MartenLotRepository(IDocumentStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    public async Task<Lot?> LoadAsync(LotId id, CancellationToken cancellationToken = default)
    {
        using var session = _store.LightweightSession();
        var stream = await session.Events
            .FetchStreamAsync(id.Value, token: cancellationToken)
            .ConfigureAwait(false);
        if (stream.Count == 0)
        {
            return null;
        }

        var domainEvents = stream.Select(streamEvent => (TideBid.BuildingBlocks.Domain.IDomainEvent)streamEvent.Data).ToList();
        return Lot.Restore(id, domainEvents);
    }

    public async Task<Result<long>> AppendNewLotAsync(
        Lot lot,
        LandingAggregate? landingToSeal,
        long expectedLandingVersion,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lot);
        var lotEvents = lot.DomainEvents;
        if (lotEvents.Count == 0)
        {
            return Result<long>.Success(lot.Version);
        }

        using var session = _store.LightweightSession();
        if (landingToSeal is not null && landingToSeal.DomainEvents.Count > 0)
        {
            session.Events.Append(
                landingToSeal.Id.Value,
                expectedLandingVersion + landingToSeal.DomainEvents.Count,
                landingToSeal.DomainEvents);
        }

        session.Events.Append(lot.Id.Value, lotEvents.Count, lotEvents);
        try
        {
            await session.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        } catch (Exception exception) when (IsVersionConflict(exception))
        {
            return Result<long>.Failure(Error.Conflict(
                LotErrorCodes.VersionConflict,
                "The lot or landing was changed after the expected version."));
        }

        return Result<long>.Success(lotEvents.Count);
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
