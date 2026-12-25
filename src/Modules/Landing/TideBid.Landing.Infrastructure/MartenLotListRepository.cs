using Marten;
using Marten.Pagination;
using TideBid.Landing.Application.Lots;
using TideBid.Landing.Infrastructure.Projections;

namespace TideBid.Landing.Infrastructure;

public sealed class MartenLotListRepository : ILotListRepository
{
    private readonly IDocumentStore _store;

    public MartenLotListRepository(IDocumentStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    public async Task<LotListPage> ListAsync(int page, int pageSize, bool descending, string? status, CancellationToken cancellationToken = default)
    {
        using var session = _store.QuerySession();
        IQueryable<LotListItem> query = session.Query<LotListItem>();
        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(item => item.Status == status);
        }

        query = descending
            ? query.OrderByDescending(item => item.CreatedAtUtc).ThenBy(item => item.Id)
            : query.OrderBy(item => item.CreatedAtUtc).ThenBy(item => item.Id);

        var pageItems = await query.ToPagedListAsync(page, pageSize, cancellationToken).ConfigureAwait(false);
        var items = pageItems.ToList();
        var landingIds = items.Select(item => item.LandingId).Distinct().ToArray();
        var summaries = await session.LoadManyAsync<LandingSummary>(landingIds, cancellationToken).ConfigureAwait(false);
        var summaryByLandingId = summaries.ToDictionary(summary => summary.Id);

        var rows = items.Select(item => ToRow(item, summaryByLandingId)).ToList();
        return new LotListPage(rows, (int)pageItems.TotalItemCount);
    }

    private static LotListRow ToRow(LotListItem item, Dictionary<Guid, LandingSummary> summaryByLandingId)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(summaryByLandingId);
        summaryByLandingId.TryGetValue(item.LandingId, out var summary);
        return new LotListRow(
            item.Id,
            item.LandingId,
            item.SpeciesCode,
            item.Grade,
            item.WeightKg,
            item.ReservePricePerKgRupiah,
            item.Version,
            item.CreatedAtUtc,
            item.Status,
            summary?.VesselName ?? string.Empty,
            summary?.CatchZoneCode ?? string.Empty,
            summary?.LandedAtUtc ?? default);
    }
}
