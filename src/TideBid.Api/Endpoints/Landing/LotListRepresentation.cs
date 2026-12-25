using TideBid.Landing.Contracts.Lots;

namespace TideBid.Api.Endpoints.Landing;

internal sealed record LotListRepresentation(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<LotListItemRepresentation> Items)
{
    public static LotListRepresentation FromList(LotListResponse list)
    {
        ArgumentNullException.ThrowIfNull(list);
        return new LotListRepresentation(
            list.Page,
            list.PageSize,
            list.TotalCount,
            list.Items.Select(LotListItemRepresentation.FromItem).ToList());
    }
}

internal sealed record LotListItemRepresentation(
    Guid LotId,
    Guid LandingId,
    string SpeciesCode,
    string SpeciesEnglishName,
    string SpeciesScientificName,
    string Grade,
    decimal WeightKg,
    long ReservePricePerKgRupiah,
    long Version,
    DateTimeOffset CreatedAtUtc,
    string Status,
    string VesselName,
    string CatchZoneCode,
    DateTimeOffset LandedAtUtc)
{
    public static LotListItemRepresentation FromItem(LotListItemResponse item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return new LotListItemRepresentation(
            item.LotId,
            item.LandingId,
            item.SpeciesCode,
            item.SpeciesEnglishName,
            item.SpeciesScientificName,
            item.Grade,
            item.WeightKg,
            item.ReservePricePerKgRupiah,
            item.Version,
            item.CreatedAtUtc,
            item.Status,
            item.VesselName,
            item.CatchZoneCode,
            item.LandedAtUtc);
    }
}
