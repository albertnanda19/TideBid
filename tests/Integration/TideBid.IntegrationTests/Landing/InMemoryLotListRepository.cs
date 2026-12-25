using TideBid.Landing.Application.Lots;
using TideBid.Landing.Domain.Lots;
using LandingAggregate = TideBid.Landing.Domain.Landings.Landing;

namespace TideBid.IntegrationTests.Landing;

internal sealed class InMemoryLotListRepository(InMemoryLotRepository lotRepository, InMemoryLandingRepository landingRepository) : ILotListRepository
{
    public Task<LotListPage> ListAsync(int page, int pageSize, bool descending, string? status, CancellationToken cancellationToken = default)
    {
        var landingsById = landingRepository.LoadAll().ToDictionary(landing => landing.Id.Value);
        var rows = lotRepository.LoadAll()
            .Select(lot => ToRow(lot, landingsById))
            .Where(row => string.IsNullOrWhiteSpace(status) || string.Equals(row.Status, status, StringComparison.Ordinal))
            .ToList();
        var ordered = descending
            ? rows.OrderByDescending(row => row.CreatedAtUtc).ThenBy(row => row.LotId)
            : rows.OrderBy(row => row.CreatedAtUtc).ThenBy(row => row.LotId);
        var items = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new LotListPage(items, rows.Count));
    }

    private static LotListRow ToRow(Lot lot, Dictionary<Guid, LandingAggregate> landingsById)
    {
        landingsById.TryGetValue(lot.LandingId.Value, out var landing);
        return new LotListRow(
            lot.Id.Value,
            lot.LandingId.Value,
            lot.Species.Code,
            lot.Grade?.Value.ToString() ?? string.Empty,
            lot.Weight.Kilograms,
            lot.ReservePricePerKg.AmountRupiah,
            lot.Version,
            lot.CreatedAtUtc,
            LotListStatus.Available,
            landing?.Vessel.Name ?? string.Empty,
            landing?.CatchZone.Value ?? string.Empty,
            landing?.LandedAt.Value ?? default);
    }
}
