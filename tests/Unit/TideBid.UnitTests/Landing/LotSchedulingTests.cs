using System.Diagnostics.CodeAnalysis;
using System.Text;
using JasperFx.Events;
using Marten;
using NSubstitute;
using Shouldly;
using TideBid.BuildingBlocks.Domain;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.LotScheduling;
using TideBid.Landing.Domain.Landings;
using TideBid.Landing.Domain.Lots;
using TideBid.Landing.Infrastructure.Projections;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-03")]
public sealed class LotSchedulingTests
{
    private static readonly LotId _lotId = LotId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ab"));

    private static readonly LandingId _landingId = LandingId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ac"));

    private static readonly Guid _sessionA = Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ad");

    private static readonly Guid _sessionB = Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ae");

    private static readonly DateTimeOffset _createdAtUtc = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _scheduledAtUtc = new(2026, 1, 2, 5, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _descheduledAtUtc = new(2026, 1, 2, 6, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _rescheduledAtUtc = new(2026, 1, 2, 7, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Schedule_WithAvailableLot_RecordsLotScheduledAndState()
    {
        var lot = RegisterLot();

        var result = lot.Schedule(_sessionA, _scheduledAtUtc);

        result.IsSuccess.ShouldBeTrue();
        lot.ScheduledSessionId.ShouldBe(_sessionA);
        lot.IsScheduled.ShouldBeTrue();
        lot.Version.ShouldBe(3);
        var scheduled = lot.DomainEvents[2].ShouldBeOfType<LotScheduled>();
        scheduled.LotId.ShouldBe(_lotId);
        scheduled.AuctionSessionId.ShouldBe(_sessionA);
        scheduled.ScheduledAtUtc.ShouldBe(_scheduledAtUtc);
    }

    [Fact]
    public void Deschedule_AfterSchedule_ClearsSessionAndRecordsLotDescheduled()
    {
        var lot = RegisterLot();
        lot.Schedule(_sessionA, _scheduledAtUtc);

        var result = lot.Deschedule(_sessionA, _descheduledAtUtc);

        result.IsSuccess.ShouldBeTrue();
        lot.ScheduledSessionId.ShouldBeNull();
        lot.IsScheduled.ShouldBeFalse();
        lot.Version.ShouldBe(4);
        var descheduled = lot.DomainEvents[3].ShouldBeOfType<LotDescheduled>();
        descheduled.LotId.ShouldBe(_lotId);
        descheduled.AuctionSessionId.ShouldBe(_sessionA);
        descheduled.DescheduledAtUtc.ShouldBe(_descheduledAtUtc);
    }

    [Fact]
    public void Schedule_AfterDeschedule_ReschedulesLotForNewSession()
    {
        var lot = RegisterLot();
        lot.Schedule(_sessionA, _scheduledAtUtc);
        lot.Deschedule(_sessionA, _descheduledAtUtc);

        var result = lot.Schedule(_sessionB, _rescheduledAtUtc);

        result.IsSuccess.ShouldBeTrue();
        lot.ScheduledSessionId.ShouldBe(_sessionB);
        lot.Version.ShouldBe(5);
        lot.DomainEvents[4].ShouldBeOfType<LotScheduled>().AuctionSessionId.ShouldBe(_sessionB);
    }

    [Fact]
    public void Schedule_WhenAlreadyScheduledForSameSession_ReturnsAlreadyScheduledConflict()
    {
        var lot = RegisterLot();
        lot.Schedule(_sessionA, _scheduledAtUtc);

        var result = lot.Schedule(_sessionA, _rescheduledAtUtc);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.AlreadyScheduled);
        result.Errors[0].Type.ShouldBe(ErrorType.Conflict);
        lot.DomainEvents.Count.ShouldBe(3);
    }

    [Fact]
    public void Schedule_WithEmptySessionId_ReturnsAuctionSessionIdRequired()
    {
        var lot = RegisterLot();

        var result = lot.Schedule(Guid.Empty, _scheduledAtUtc);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.AuctionSessionIdRequired);
        result.Errors[0].Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void Deschedule_WhenNotScheduled_ReturnsNotScheduledConflict()
    {
        var lot = RegisterLot();

        var result = lot.Deschedule(_sessionA, _descheduledAtUtc);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.NotScheduled);
        result.Errors[0].Type.ShouldBe(ErrorType.Conflict);
        lot.DomainEvents.Count.ShouldBe(2);
    }

    [Fact]
    public void Deschedule_ForDifferentSession_ReturnsNotScheduledConflict()
    {
        var lot = RegisterLot();
        lot.Schedule(_sessionA, _scheduledAtUtc);

        var result = lot.Deschedule(_sessionB, _descheduledAtUtc);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.NotScheduled);
        lot.ScheduledSessionId.ShouldBe(_sessionA);
    }

    [Fact]
    public void Restore_WithScheduledDescheduledAndRescheduledEvents_RebuildsEqualState()
    {
        var lot = RegisterLot();
        lot.Schedule(_sessionA, _scheduledAtUtc);
        lot.Deschedule(_sessionA, _descheduledAtUtc);
        lot.Schedule(_sessionB, _rescheduledAtUtc);
        var events = lot.DomainEvents.ToList<IDomainEvent>();

        var restored = Lot.Restore(_lotId, events);

        restored.ScheduledSessionId.ShouldBe(_sessionB);
        restored.IsScheduled.ShouldBeTrue();
        restored.Version.ShouldBe(5);
        restored.Grade.ShouldBe(lot.Grade);
    }

    [Fact]
    public void Restore_WithDescheduledEventWithoutSchedule_ThrowsInvalidOperationException()
    {
        var lot = RegisterLot();
        var events = lot.DomainEvents.ToList<IDomainEvent>();
        events.Add(new LotDescheduled(_lotId, _sessionA, _descheduledAtUtc));

        Should.Throw<InvalidOperationException>(() => Lot.Restore(_lotId, events));
    }

    [Fact]
    public void Apply_WithLotScheduled_SetsScheduledStatusSessionAndVersion()
    {
        var item = new LotListItem { Id = _lotId.Value, Status = LotListStatus.Available };
        var scheduled = new LotScheduled(_lotId, _sessionA, _scheduledAtUtc);
        var streamEvent = Substitute.For<IEvent<LotScheduled>>();
        streamEvent.Data.Returns(scheduled);
        streamEvent.Version.Returns(3L);

        LotListProjection.Apply(streamEvent, item);

        item.Status.ShouldBe(LotListStatus.Scheduled);
        item.AuctionSessionId.ShouldBe(_sessionA);
        item.Version.ShouldBe(3L);
    }

    [Fact]
    public void Apply_WithLotDescheduled_SetsAvailableStatusAndClearsSession()
    {
        var item = new LotListItem { Id = _lotId.Value, Status = LotListStatus.Scheduled, AuctionSessionId = _sessionA };
        var descheduled = new LotDescheduled(_lotId, _sessionA, _descheduledAtUtc);
        var streamEvent = Substitute.For<IEvent<LotDescheduled>>();
        streamEvent.Data.Returns(descheduled);
        streamEvent.Version.Returns(4L);

        LotListProjection.Apply(streamEvent, item);

        item.Status.ShouldBe(LotListStatus.Available);
        item.AuctionSessionId.ShouldBeNull();
        item.Version.ShouldBe(4L);
    }

    [Fact]
    public void LotScheduledAndLotDescheduled_WithMartenSerializer_RoundTripToEqualEvents()
    {
        using var store = CreateStore();
        var serializer = store.Options.Serializer();
        var scheduled = new LotScheduled(_lotId, _sessionA, _scheduledAtUtc);
        var descheduled = new LotDescheduled(_lotId, _sessionA, _descheduledAtUtc);

        RoundTrip<LotScheduled>(serializer, scheduled).ShouldBe(scheduled);
        RoundTrip<LotDescheduled>(serializer, descheduled).ShouldBe(descheduled);
    }

    [Fact]
    public void DocumentIdFor_SameLotAndSession_ReturnsSameIdAndDiffersBySession()
    {
        var first = LotSchedulingCancellation.DocumentIdFor(_lotId.Value, _sessionA);
        var repeated = LotSchedulingCancellation.DocumentIdFor(_lotId.Value, _sessionA);
        var otherSession = LotSchedulingCancellation.DocumentIdFor(_lotId.Value, _sessionB);

        repeated.ShouldBe(first);
        otherSession.ShouldNotBe(first);
        first.ShouldNotBe(Guid.Empty);
    }

    private static Lot RegisterLot()
    {
        var declaration = LotDeclaration.TryCreate("SKJ", "A", 12.50m, 30000L).Value;
        var result = Lot.Register(_lotId, _landingId, declaration.Species, declaration.Weight, declaration.ReservePricePerKg, "officer-1", _createdAtUtc);
        result.IsSuccess.ShouldBeTrue();
        var lot = result.Value;
        lot.AssignGrade(LotGrade.GradeA, "officer-1", _createdAtUtc).IsSuccess.ShouldBeTrue();
        return lot;
    }

    private static T RoundTrip<T>(ISerializer serializer, T value)
        where T : class
    {
        string json = serializer.ToJson(value);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var result = serializer.FromJson<T>(stream);
        result.ShouldNotBeNull();
        return result;
    }

    private static DocumentStore CreateStore()
    {
        return DocumentStore.For(options => options.Connection("Host=localhost;Port=5432;Database=tidebid;Username=lot-test;Password=lot-test"));
    }
}
