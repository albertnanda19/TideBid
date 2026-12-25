using Marten;
using TideBid.Auction.Contracts.V1;
using TideBid.BuildingBlocks.Domain;
using TideBid.Landing.Domain.Lots;

namespace TideBid.Landing.Application.LotScheduling;

public static class AuctionSessionSchedulingHandler
{
    public static Task HandleAsync(AuctionSessionComposed message, IDocumentSession session, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(session);
        return ApplyAsync(message.EventId, message.AuctionSessionId, message.LotIds, message.OccurredAt, isCancellation: false, session, cancellationToken);
    }

    public static Task HandleAsync(AuctionSessionCancelled message, IDocumentSession session, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(session);
        return ApplyAsync(message.EventId, message.AuctionSessionId, message.LotIds, message.OccurredAt, isCancellation: true, session, cancellationToken);
    }

    private static async Task ApplyAsync(
        Guid eventId,
        Guid auctionSessionId,
        IReadOnlyList<Guid> lotIds,
        DateTimeOffset occurredAtUtc,
        bool isCancellation,
        IDocumentSession session,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lotIds);
        ArgumentNullException.ThrowIfNull(session);
        var processed = await session.LoadAsync<ProcessedAuctionSessionEvent>(eventId, cancellationToken).ConfigureAwait(false);
        if (processed is not null)
        {
            return;
        }

        session.Store(new ProcessedAuctionSessionEvent
        {
            Id = eventId,
            AuctionSessionId = auctionSessionId,
            OccurredAtUtc = occurredAtUtc.ToUniversalTime()
        });
        foreach (var lotId in lotIds.Distinct())
        {
            await ApplyToLotAsync(lotId, auctionSessionId, occurredAtUtc.ToUniversalTime(), isCancellation, session, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task ApplyToLotAsync(
        Guid lotId,
        Guid auctionSessionId,
        DateTimeOffset occurredAtUtc,
        bool isCancellation,
        IDocumentSession session,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        var state = await session.LoadAsync<LotSchedulingState>(lotId, cancellationToken).ConfigureAwait(false)
            ?? new LotSchedulingState { Id = lotId };
        var previousSessionId = await EffectiveSessionAsync(state, lotId, session, cancellationToken).ConfigureAwait(false);
        Guid? effectiveSessionId;
        if (isCancellation)
        {
            var recorded = await LoadCancellationAsync(lotId, auctionSessionId, session, cancellationToken).ConfigureAwait(false);
            if (recorded is not null && recorded.OccurredAtUtc >= occurredAtUtc)
            {
                return;
            }

            session.Store(new LotSchedulingCancellation
            {
                Id = LotSchedulingCancellation.DocumentIdFor(lotId, auctionSessionId),
                LotId = lotId,
                AuctionSessionId = auctionSessionId,
                OccurredAtUtc = occurredAtUtc
            });
            effectiveSessionId = state.LatestComposeSessionId == auctionSessionId
                && occurredAtUtc > state.LatestComposeOccurredAtUtc
                ? null
                : previousSessionId;
        } else
        {
            if (occurredAtUtc <= state.LatestComposeOccurredAtUtc)
            {
                return;
            }

            state.LatestComposeSessionId = auctionSessionId;
            state.LatestComposeOccurredAtUtc = occurredAtUtc;
            session.Store(state);
            var cancellation = await LoadCancellationAsync(lotId, auctionSessionId, session, cancellationToken).ConfigureAwait(false);
            effectiveSessionId = cancellation is not null && cancellation.OccurredAtUtc > occurredAtUtc
                ? null
                : auctionSessionId;
        }

        if (effectiveSessionId == previousSessionId)
        {
            return;
        }

        var stream = await session.Events.FetchStreamAsync(lotId, token: cancellationToken).ConfigureAwait(false);
        if (stream.Count == 0)
        {
            return;
        }

        var domainEvents = stream.Select(streamEvent => (IDomainEvent)streamEvent.Data).ToList();
        var lot = Lot.Restore(LotId.FromGuid(lotId), domainEvents);
        long expectedVersion = lot.Version;
        var result = effectiveSessionId is null
            ? lot.Deschedule(previousSessionId!.Value, occurredAtUtc)
            : lot.Schedule(effectiveSessionId.Value, occurredAtUtc);
        if (result.IsFailure)
        {
            throw new InvalidOperationException(result.Errors[0].Message);
        }

        session.Events.Append(lotId, expectedVersion + lot.DomainEvents.Count, lot.DomainEvents);
    }

    private static async Task<Guid?> EffectiveSessionAsync(
        LotSchedulingState state,
        Guid lotId,
        IDocumentSession session,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(session);
        if (state.LatestComposeSessionId is null)
        {
            return null;
        }

        var cancellation = await LoadCancellationAsync(lotId, state.LatestComposeSessionId.Value, session, cancellationToken).ConfigureAwait(false);
        if (cancellation is not null && cancellation.OccurredAtUtc > state.LatestComposeOccurredAtUtc)
        {
            return null;
        }

        return state.LatestComposeSessionId;
    }

    private static Task<LotSchedulingCancellation?> LoadCancellationAsync(
        Guid lotId,
        Guid auctionSessionId,
        IDocumentSession session,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.LoadAsync<LotSchedulingCancellation>(
            LotSchedulingCancellation.DocumentIdFor(lotId, auctionSessionId),
            cancellationToken);
    }
}
