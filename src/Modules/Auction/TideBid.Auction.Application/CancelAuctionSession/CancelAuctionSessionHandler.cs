using Marten;
using TideBid.Auction.Application.Sessions;
using TideBid.Auction.Contracts.Sessions;
using TideBid.Auction.Contracts.V1;
using TideBid.Auction.Domain.Sessions;
using TideBid.BuildingBlocks.Results;
using Wolverine;

namespace TideBid.Auction.Application.CancelAuctionSession;

public static class CancelAuctionSessionHandler
{
    public static async Task<Result<AuctionSessionResponse>> Handle(
        CancelAuctionSessionCommand command,
        IDocumentSession session,
        IMessageBus bus,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(timeProvider);
        if (command.AuctionSessionId == Guid.Empty)
        {
            return Result<AuctionSessionResponse>.Failure(Error.Validation(
                AuctionSessionErrorCodes.IdRequired,
                "Auction session id is required."));
        }

        var document = await session.LoadAsync<AuctionSessionDocument>(command.AuctionSessionId, cancellationToken).ConfigureAwait(false);
        if (document is null)
        {
            return Result<AuctionSessionResponse>.Failure(Error.NotFound(
                AuctionSessionErrorCodes.NotFound,
                "Auction session was not found."));
        }

        var sessionAggregate = AuctionSessionDocumentMapper.ToDomain(document);
        var cancelled = sessionAggregate.Cancel(command.CancelledBy, timeProvider);
        if (cancelled.IsFailure)
        {
            return Result<AuctionSessionResponse>.Failure(cancelled.Errors);
        }

        AuctionSessionDocumentMapper.ApplyCancellation(document, sessionAggregate);
        session.Store(document);
        foreach (var lot in document.Lots)
        {
            session.Delete<AuctionLotLockDocument>(lot.LotId);
        }

        var lotIds = document.Lots.Select(lot => lot.LotId).ToArray();
        await bus.PublishAsync(new AuctionSessionCancelled(document.Id, lotIds)).ConfigureAwait(false);
        return Result<AuctionSessionResponse>.Success(AuctionSessionDocumentMapper.ToResponse(sessionAggregate));
    }
}
