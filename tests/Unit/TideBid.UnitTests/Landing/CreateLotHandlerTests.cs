using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.CreateLot;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Application.Lots;
using TideBid.Landing.Contracts.Lots;
using TideBid.Landing.Domain.Landings;
using TideBid.Landing.Domain.Lots;
using LandingAggregate = TideBid.Landing.Domain.Landings.Landing;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-02")]
public sealed class CreateLotHandlerTests
{
    private static readonly LandingId _landingId = LandingId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ab"));

    private static readonly DateTimeOffset _now = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task HandleAsync_WithUnsealedLanding_SealsLandingAtomicallyAndReturnsLot()
    {
        var landingRepository = Substitute.For<ILandingRepository>();
        landingRepository.LoadAsync(_landingId, Arg.Any<CancellationToken>()).Returns(CreateRecordedLanding());
        var lotRepository = Substitute.For<ILotRepository>();
        Lot? capturedLot = null;
        LandingAggregate? capturedLandingToSeal = null;
        long capturedExpected = -1;
        lotRepository.AppendNewLotAsync(Arg.Any<Lot>(), Arg.Any<LandingAggregate?>(), Arg.Any<long>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                capturedLot = call.ArgAt<Lot>(0);
                capturedLandingToSeal = call.ArgAt<LandingAggregate?>(1);
                capturedExpected = call.ArgAt<long>(2);
                return Result<long>.Success(2L);
            });
        var handler = CreateHandler(landingRepository, lotRepository);
        var command = new CreateLotCommand(_landingId.Value, "YFT", "A", 25.50m, 45000L, "officer-1");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.LandingId.ShouldBe(_landingId.Value);
        result.Value.LotId.ShouldNotBe(Guid.Empty);
        result.Value.SpeciesCode.ShouldBe("YFT");
        result.Value.SpeciesEnglishName.ShouldBe("Yellowfin Tuna");
        result.Value.SpeciesScientificName.ShouldBe("Thunnus albacares");
        result.Value.Grade.ShouldBe("A");
        result.Value.WeightKg.ShouldBe(25.50m);
        result.Value.ReservePricePerKgRupiah.ShouldBe(45000L);
        result.Value.Version.ShouldBe(2);
        result.Value.CreatedAtUtc.ShouldBe(_now);
        capturedLot.ShouldNotBeNull();
        capturedLot.DomainEvents.Count.ShouldBe(2);
        capturedLot.DomainEvents[0].ShouldBeOfType<LotRegistered>();
        capturedLot.DomainEvents[1].ShouldBeOfType<LotGraded>();
        capturedLandingToSeal.ShouldNotBeNull();
        capturedExpected.ShouldBe(1L);
        var sealedEvent = capturedLandingToSeal.DomainEvents.Single(domainEvent => domainEvent is LandingSealed).ShouldBeOfType<LandingSealed>();
        sealedEvent.SealedBy.ShouldBe("officer-1");
        sealedEvent.SealedAtUtc.ShouldBe(_now);
    }

    [Fact]
    public async Task HandleAsync_WithSealedLanding_DoesNotSealAgain()
    {
        var landingRepository = Substitute.For<ILandingRepository>();
        landingRepository.LoadAsync(_landingId, Arg.Any<CancellationToken>()).Returns(CreateSealedLanding());
        var lotRepository = Substitute.For<ILotRepository>();
        LandingAggregate? capturedLandingToSeal = default;
        bool appendCalled = false;
        lotRepository.AppendNewLotAsync(Arg.Any<Lot>(), Arg.Any<LandingAggregate?>(), Arg.Any<long>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                appendCalled = true;
                capturedLandingToSeal = call.ArgAt<LandingAggregate?>(1);
                return Result<long>.Success(2L);
            });
        var handler = CreateHandler(landingRepository, lotRepository);
        var command = new CreateLotCommand(_landingId.Value, "SKJ", "B", 10m, 30000L, "officer-1");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        appendCalled.ShouldBeTrue();
        capturedLandingToSeal.ShouldBeNull();
    }

    [Fact]
    public async Task HandleAsync_WithMultipleInvalidFields_ReturnsAllValidationErrorsWithoutLoadingOrAppending()
    {
        var landingRepository = Substitute.For<ILandingRepository>();
        var lotRepository = Substitute.For<ILotRepository>();
        var handler = CreateHandler(landingRepository, lotRepository);
        var command = new CreateLotCommand(Guid.Empty, null, "D", 1.234m, 0L, " ");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe(
        [
            LotErrorCodes.LandingIdRequired,
            LotErrorCodes.SpeciesRequired,
            LotErrorCodes.GradeUnsupported,
            LotErrorCodes.WeightInvalidScale,
            LotErrorCodes.ReservePriceNotPositive,
            LotErrorCodes.CreatedByRequired,
        ]);
        result.Errors.ShouldAllBe(error => error.Type == ErrorType.Validation);
        await landingRepository.DidNotReceive().LoadAsync(Arg.Any<LandingId>(), Arg.Any<CancellationToken>());
        await lotRepository.DidNotReceive().AppendNewLotAsync(Arg.Any<Lot>(), Arg.Any<LandingAggregate?>(), Arg.Any<long>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenLandingMissing_ReturnsLandingNotFoundWithoutAppending()
    {
        var landingRepository = Substitute.For<ILandingRepository>();
        landingRepository.LoadAsync(_landingId, Arg.Any<CancellationToken>()).Returns((LandingAggregate?)null);
        var lotRepository = Substitute.For<ILotRepository>();
        var handler = CreateHandler(landingRepository, lotRepository);
        var command = new CreateLotCommand(_landingId.Value, "SKJ", "A", 10m, 30000L, "officer-1");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.LandingNotFound);
        result.Errors[0].Type.ShouldBe(ErrorType.NotFound);
        await lotRepository.DidNotReceive().AppendNewLotAsync(Arg.Any<Lot>(), Arg.Any<LandingAggregate?>(), Arg.Any<long>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenAppendReportsConflict_ReturnsVersionConflictWithoutException()
    {
        var landingRepository = Substitute.For<ILandingRepository>();
        landingRepository.LoadAsync(_landingId, Arg.Any<CancellationToken>()).Returns(CreateRecordedLanding());
        var lotRepository = Substitute.For<ILotRepository>();
        lotRepository.AppendNewLotAsync(Arg.Any<Lot>(), Arg.Any<LandingAggregate?>(), Arg.Any<long>(), Arg.Any<CancellationToken>())
            .Returns(Result<long>.Failure(Error.Conflict(LotErrorCodes.VersionConflict, "The lot or landing was changed after the expected version.")));
        var handler = CreateHandler(landingRepository, lotRepository);
        var command = new CreateLotCommand(_landingId.Value, "SKJ", "A", 10m, 30000L, "officer-1");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.VersionConflict);
        result.Errors[0].Type.ShouldBe(ErrorType.Conflict);
    }

    private static CreateLotHandler CreateHandler(ILandingRepository landingRepository, ILotRepository lotRepository)
    {
        var timeProvider = new FakeTimeProvider(_now);
        return new CreateLotHandler(landingRepository, lotRepository, new CreateLotValidator(), timeProvider);
    }

    private static LandingAggregate CreateRecordedLanding()
    {
        var declaration = LandingDeclaration.TryCreate("KM Sinar", "REG-001", "Budi", "571", "2026-01-02T03:00:00Z", _now).Value;
        var landing = LandingAggregate.Record(_landingId, declaration, "officer-1", _now).Value;
        landing.ClearDomainEvents();
        return landing;
    }

    private static LandingAggregate CreateSealedLanding()
    {
        var landing = CreateRecordedLanding();
        landing.Seal("officer-0", _now);
        landing.ClearDomainEvents();
        return landing;
    }
}
