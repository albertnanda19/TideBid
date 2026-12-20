using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using TideBid.BuildingBlocks.Domain;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.GetLanding;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Application.SealLanding;
using TideBid.Landing.Contracts.Landings;
using TideBid.Landing.Domain.Landings;
using LandingAggregate = TideBid.Landing.Domain.Landings.Landing;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-01")]
public sealed class SealAndGetLandingHandlerTests
{
    private static readonly LandingId _id = LandingId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ab"));

    private static readonly DateTimeOffset _now = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _later = new(2026, 1, 2, 5, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task SealAsync_WithUnsealedLanding_AppendsSealedEventOnce()
    {
        var repository = CreateRepositoryReturning(RestoredLanding());
        IReadOnlyList<IDomainEvent>? capturedEvents = default;
        long capturedExpected = -1;
        repository.AppendAsync(Arg.Any<LandingId>(), Arg.Any<long>(), Arg.Any<IReadOnlyList<IDomainEvent>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                capturedExpected = call.ArgAt<long>(1);
                capturedEvents = call.ArgAt<IReadOnlyList<IDomainEvent>>(2);
                return Result<long>.Success(capturedExpected + capturedEvents.Count);
            });
        var handler = new SealLandingHandler(repository, new FakeTimeProvider(_later));

        var result = await handler.HandleAsync(new SealLandingCommand(_id, "auctioneer-1"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.IsSealed.ShouldBeTrue();
        result.Value.Version.ShouldBe(2);
        capturedExpected.ShouldBe(1);
        capturedEvents.ShouldNotBeNull();
        capturedEvents.Count.ShouldBe(1);
        var sealedEvent = capturedEvents[0].ShouldBeOfType<LandingSealed>();
        sealedEvent.LandingId.ShouldBe(_id);
        sealedEvent.SealedAtUtc.ShouldBe(_later);
        sealedEvent.SealedBy.ShouldBe("auctioneer-1");
    }

    [Fact]
    public async Task SealAsync_WhenAlreadySealed_SucceedsWithoutAppending()
    {
        var landing = RestoredLanding();
        landing.Seal("auctioneer-1", _later);
        landing.ClearDomainEvents();
        var repository = CreateRepositoryReturning(landing);
        var handler = new SealLandingHandler(repository, new FakeTimeProvider(_later));

        var result = await handler.HandleAsync(new SealLandingCommand(_id, "auctioneer-1"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.IsSealed.ShouldBeTrue();
        result.Value.Version.ShouldBe(2);
        await repository.DidNotReceive().AppendAsync(Arg.Any<LandingId>(), Arg.Any<long>(), Arg.Any<IReadOnlyList<IDomainEvent>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SealAsync_WhenLandingNotFound_ReturnsNotFoundError()
    {
        var repository = Substitute.For<ILandingRepository>();
        repository.LoadAsync(Arg.Any<LandingId>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult<LandingAggregate?>(null));
        var handler = new SealLandingHandler(repository, new FakeTimeProvider(_later));

        var result = await handler.HandleAsync(new SealLandingCommand(_id, "auctioneer-1"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.NotFound);
        result.Errors[0].Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public async Task SealAsync_WithEmptyId_ReturnsValidationErrorWithoutLoading()
    {
        var repository = Substitute.For<ILandingRepository>();
        var handler = new SealLandingHandler(repository, new FakeTimeProvider(_later));

        var result = await handler.HandleAsync(new SealLandingCommand(LandingId.Empty, "auctioneer-1"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.IdRequired);
        result.Errors[0].Type.ShouldBe(ErrorType.Validation);
        await repository.DidNotReceive().LoadAsync(Arg.Any<LandingId>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SealAsync_WithMissingSealer_ReturnsValidationErrorWithoutLoading()
    {
        var repository = Substitute.For<ILandingRepository>();
        var handler = new SealLandingHandler(repository, new FakeTimeProvider(_later));

        var result = await handler.HandleAsync(new SealLandingCommand(_id, " "), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.SealedByRequired);
        result.Errors[0].Type.ShouldBe(ErrorType.Validation);
        await repository.DidNotReceive().LoadAsync(Arg.Any<LandingId>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetAsync_WhenLandingExists_ReturnsCurrentState()
    {
        var repository = CreateRepositoryReturning(RestoredLanding());
        var handler = new GetLandingHandler(repository);

        var result = await handler.HandleAsync(new GetLandingQuery(_id.Value), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.LandingId.ShouldBe(_id.Value);
        result.Value.VesselName.ShouldBe("KM Sinar");
        result.Value.VesselRegistrationNumber.ShouldBe("REG-001");
        result.Value.SkipperName.ShouldBe("Budi");
        result.Value.CatchZoneCode.ShouldBe("571");
        result.Value.LandedAtUtc.ShouldBe(new DateTimeOffset(2026, 1, 2, 3, 0, 0, TimeSpan.Zero));
        result.Value.RecordedAtUtc.ShouldBe(_now);
        result.Value.RecordedBy.ShouldBe("officer-1");
        result.Value.IsSealed.ShouldBeFalse();
        result.Value.Version.ShouldBe(1);
    }

    [Fact]
    public async Task GetAsync_WhenLandingNotFound_ReturnsNotFoundError()
    {
        var repository = Substitute.For<ILandingRepository>();
        repository.LoadAsync(Arg.Any<LandingId>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult<LandingAggregate?>(null));
        var handler = new GetLandingHandler(repository);

        var result = await handler.HandleAsync(new GetLandingQuery(_id.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.NotFound);
        result.Errors[0].Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public async Task GetAsync_WithEmptyId_ReturnsValidationErrorWithoutLoading()
    {
        var repository = Substitute.For<ILandingRepository>();
        var handler = new GetLandingHandler(repository);

        var result = await handler.HandleAsync(new GetLandingQuery(Guid.Empty), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.IdRequired);
        await repository.DidNotReceive().LoadAsync(Arg.Any<LandingId>(), Arg.Any<CancellationToken>());
    }

    private static ILandingRepository CreateRepositoryReturning(LandingAggregate landing)
    {
        var repository = Substitute.For<ILandingRepository>();
        repository.LoadAsync(Arg.Any<LandingId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<LandingAggregate?>(landing));
        return repository;
    }

    private static LandingAggregate RestoredLanding()
    {
        var declaration = LandingDeclaration.TryCreate("KM Sinar", "REG-001", "Budi", "571", "2026-01-02T03:00:00Z", _now).Value;
        var landing = LandingAggregate.Record(_id, declaration, "officer-1", _now).Value;
        landing.ClearDomainEvents();
        return landing;
    }
}
