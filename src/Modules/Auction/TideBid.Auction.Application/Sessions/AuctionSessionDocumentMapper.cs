using TideBid.Auction.Contracts.Sessions;
using TideBid.Auction.Domain.Sessions;
using TideBid.BuildingBlocks.Money;

namespace TideBid.Auction.Application.Sessions;

public static class AuctionSessionDocumentMapper
{
    public static AuctionSessionDocument FromDomain(AuctionSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var document = new AuctionSessionDocument
        {
            Id = session.Id.Value,
            TickIntervalMilliseconds = (int)session.TickInterval.TotalMilliseconds,
            ComposedBy = session.ComposedBy,
            ComposedAtUtc = session.ComposedAtUtc,
            IsCancelled = session.IsCancelled,
            CancelledBy = session.CancelledBy,
            CancelledAtUtc = session.CancelledAtUtc,
        };
        foreach (var lot in session.Lots)
        {
            document.Lots.Add(new AuctionSessionLotDocument
            {
                LotId = lot.LotId,
                ReservePricePerKgRupiah = lot.ReservePricePerKg.AmountRupiah,
                StartingPricePerKgRupiah = lot.StartingPricePerKg.AmountRupiah,
                PriceStepPerKgRupiah = lot.PriceStepPerKg.AmountRupiah,
            });
        }

        return document;
    }

    public static AuctionSession ToDomain(AuctionSessionDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var lots = document.Lots.Select(lot => new SessionLot(
            lot.LotId,
            Money.FromRupiah(lot.ReservePricePerKgRupiah),
            Money.FromRupiah(lot.StartingPricePerKgRupiah),
            Money.FromRupiah(lot.PriceStepPerKgRupiah))).ToArray();
        return AuctionSession.Restore(
            AuctionSessionId.FromGuid(document.Id),
            lots,
            TimeSpan.FromMilliseconds(document.TickIntervalMilliseconds),
            document.ComposedBy,
            document.ComposedAtUtc,
            document.IsCancelled,
            document.CancelledBy,
            document.CancelledAtUtc);
    }

    public static void ApplyCancellation(AuctionSessionDocument document, AuctionSession session)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(session);
        document.IsCancelled = session.IsCancelled;
        document.CancelledBy = session.CancelledBy;
        document.CancelledAtUtc = session.CancelledAtUtc;
    }

    public static AuctionSessionResponse ToResponse(AuctionSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var lots = session.Lots.Select(lot => new AuctionSessionLotResponse(
            lot.LotId,
            lot.ReservePricePerKg.AmountRupiah,
            lot.StartingPricePerKg.AmountRupiah,
            lot.PriceStepPerKg.AmountRupiah)).ToArray();
        return new AuctionSessionResponse(
            session.Id.Value,
            lots,
            (int)session.TickInterval.TotalMilliseconds,
            session.ComposedBy,
            session.ComposedAtUtc,
            session.IsCancelled,
            session.CancelledBy,
            session.CancelledAtUtc);
    }
}
