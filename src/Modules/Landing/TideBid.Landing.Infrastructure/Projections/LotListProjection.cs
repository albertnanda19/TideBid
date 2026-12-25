using JasperFx.Events;
using Marten.Events.Aggregation;
using TideBid.Landing.Domain.Lots;

namespace TideBid.Landing.Infrastructure.Projections;

public sealed partial class LotListProjection : SingleStreamProjection<LotListItem, Guid>
{
    public static LotListItem Create(IEvent<LotRegistered> registered)
    {
        ArgumentNullException.ThrowIfNull(registered);
        return new LotListItem
        {
            Id = registered.Data.LotId.Value,
            LandingId = registered.Data.LandingId.Value,
            SpeciesCode = registered.Data.SpeciesCode,
            Grade = string.Empty,
            WeightKg = registered.Data.WeightKg,
            ReservePricePerKgRupiah = registered.Data.ReservePricePerKgRupiah,
            Version = registered.Version,
            CreatedAtUtc = registered.Data.CreatedAtUtc,
            Status = LotListStatus.Available
        };
    }

    public static void Apply(IEvent<LotGraded> graded, LotListItem item)
    {
        ArgumentNullException.ThrowIfNull(graded);
        ArgumentNullException.ThrowIfNull(item);
        item.Grade = graded.Data.Grade;
        item.Version = graded.Version;
    }
}
