using Marten;
using TideBid.Auction.Application.Sessions;
using TideBid.Auction.Contracts.Sessions;
using TideBid.Auction.Domain.Sessions;
using TideBid.BuildingBlocks.Results;

namespace TideBid.Auction.Application.GetAuctionSession;

public static class GetAuctionSessionHandler
{
    public static async Task<Result<AuctionSessionResponse>> Handle(
        GetAuctionSessionQuery query,
        IDocumentOperations operations,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(operations);
        if (query.AuctionSessionId == Guid.Empty)
        {
            return Result<AuctionSessionResponse>.Failure(Error.Validation(
                AuctionSessionErrorCodes.IdRequired,
                "Auction session id is required."));
        }

        var document = await operations.LoadAsync<AuctionSessionDocument>(query.AuctionSessionId, cancellationToken).ConfigureAwait(false);
        if (document is null)
        {
            return Result<AuctionSessionResponse>.Failure(Error.NotFound(
                AuctionSessionErrorCodes.NotFound,
                "Auction session was not found."));
        }

        var sessionAggregate = AuctionSessionDocumentMapper.ToDomain(document);
        return Result<AuctionSessionResponse>.Success(AuctionSessionDocumentMapper.ToResponse(sessionAggregate));
    }
}
