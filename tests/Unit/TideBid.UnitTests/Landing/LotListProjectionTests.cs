using System.Diagnostics.CodeAnalysis;
using JasperFx.Events;
using NSubstitute;
using Shouldly;
using TideBid.Landing.Domain.Landings;
using TideBid.Landing.Domain.Lots;
using TideBid.Landing.Infrastructure.Projections;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-03")]
public sealed class LotListProjectionTests
{
    private static readonly LotId _lotId = LotId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ab"));

    private static readonly LandingId _landingId = LandingId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ac"));

    private static readonly DateTimeOffset _createdAtUtc = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _landedAtUtc = new(2026, 1, 2, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_WithLotRegistered_ReturnsAvailableItem()
    {
        var registered = new LotRegistered(_lotId, _landingId, "SKJ", 12.50m, 30000L, _createdAtUtc, "officer-1");
        var streamEvent = Substitute.For<IEvent<LotRegistered>>();
        streamEvent.Data.Returns(registered);
        streamEvent.Version.Returns(1L);

        var item = LotListProjection.Create(streamEvent);

        item.Id.ShouldBe(_lotId.Value);
        item.LandingId.ShouldBe(_landingId.Value);
        item.SpeciesCode.ShouldBe("SKJ");
        item.WeightKg.ShouldBe(12.50m);
        item.ReservePricePerKgRupiah.ShouldBe(30000L);
        item.CreatedAtUtc.ShouldBe(_createdAtUtc);
        item.Status.ShouldBe(LotListStatus.Available);
        item.Version.ShouldBe(1L);
    }

    [Fact]
    public void Apply_WithLotGraded_SetsGradeAndVersion()
    {
        var item = new LotListItem { Id = _lotId.Value, Status = LotListStatus.Available };
        var graded = new LotGraded(_lotId, "B", _createdAtUtc, "officer-1");
        var streamEvent = Substitute.For<IEvent<LotGraded>>();
        streamEvent.Data.Returns(graded);
        streamEvent.Version.Returns(2L);

        LotListProjection.Apply(streamEvent, item);

        item.Grade.ShouldBe("B");
        item.Version.ShouldBe(2L);
        item.Status.ShouldBe(LotListStatus.Available);
    }

    [Fact]
    public void Create_WithLandingRecorded_ReturnsSummaryWithVesselFields()
    {
        var recorded = new LandingRecorded(_landingId, "KM Sinar", "REG-001", "Budi", "571", _landedAtUtc, _createdAtUtc, "officer-1");
        var streamEvent = Substitute.For<IEvent<LandingRecorded>>();
        streamEvent.Data.Returns(recorded);

        var summary = LandingSummaryProjection.Create(streamEvent);

        summary.Id.ShouldBe(_landingId.Value);
        summary.VesselName.ShouldBe("KM Sinar");
        summary.CatchZoneCode.ShouldBe("571");
        summary.LandedAtUtc.ShouldBe(_landedAtUtc);
    }

    [Fact]
    public void Apply_WithLandingCorrected_UpdatesVesselFields()
    {
        var summary = new LandingSummary { Id = _landingId.Value, VesselName = "KM Lama", CatchZoneCode = "571", LandedAtUtc = _landedAtUtc };
        var correctedAtUtc = _landedAtUtc.AddDays(1);
        var corrected = new LandingCorrected(_landingId, "KM Baru", "REG-002", "Budi", "572", correctedAtUtc, _createdAtUtc, "officer-1");
        var streamEvent = Substitute.For<IEvent<LandingCorrected>>();
        streamEvent.Data.Returns(corrected);

        LandingSummaryProjection.Apply(streamEvent, summary);

        summary.VesselName.ShouldBe("KM Baru");
        summary.CatchZoneCode.ShouldBe("572");
        summary.LandedAtUtc.ShouldBe(correctedAtUtc);
    }
}
