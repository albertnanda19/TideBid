using JasperFx.Events;
using Marten.Events.Aggregation;
using TideBid.Landing.Domain.Landings;

namespace TideBid.Landing.Infrastructure.Projections;

public sealed partial class LandingSummaryProjection : SingleStreamProjection<LandingSummary, Guid>
{
    public static LandingSummary Create(IEvent<LandingRecorded> recorded)
    {
        ArgumentNullException.ThrowIfNull(recorded);
        return new LandingSummary
        {
            Id = recorded.Data.LandingId.Value,
            VesselName = recorded.Data.VesselName,
            CatchZoneCode = recorded.Data.CatchZoneCode,
            LandedAtUtc = recorded.Data.LandedAtUtc
        };
    }

    public static void Apply(IEvent<LandingCorrected> corrected, LandingSummary summary)
    {
        ArgumentNullException.ThrowIfNull(corrected);
        ArgumentNullException.ThrowIfNull(summary);
        summary.VesselName = corrected.Data.VesselName;
        summary.CatchZoneCode = corrected.Data.CatchZoneCode;
        summary.LandedAtUtc = corrected.Data.LandedAtUtc;
    }
}
