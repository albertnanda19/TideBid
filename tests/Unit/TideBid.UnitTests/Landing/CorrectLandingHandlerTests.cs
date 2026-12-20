using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using TideBid.BuildingBlocks.Domain;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.CorrectLanding;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Contracts.Landings;
using TideBid.Landing.Domain.Landings;
using LandingAggregate = TideBid.Landing.Domain.Landings.Landing;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-01")]
public sealed class CorrectLandingHandlerTests
{
    private static readonly LandingId _id = LandingId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ab"));

    private static readonly DateTimeOffset _now = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _later = new(2026, 1, 2, 5, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task HandleAsync_WithValidCorrection_AppendsCorrectedEventWithExpectedVersion()
    {
        var landing = RestoredLanding();
        var repository = CreateRepositoryReturning(landing);
        IReadOnlyList<IDomainEvent>? capturedEvents = default;
        long capturedExpected = -1;
        repository.AppendAsync(Arg.Any<LandingId>(), Arg.Any<long>(), Arg.Any<IReadOnlyList<IDomainEvent>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                capturedExpected = call.ArgAt<long>(1);
                capturedEvents = call.ArgAt<IReadOnlyList<IDomainEvent>>(2);
                return Result<long>.Success(capturedExpected + capturedEvents.Count);
            });
        var handler = CreateHandler(repository);
        var command = new CorrectLandingCommand(_id.Value, "KM Baru", "REG-002", "Andi", "712", "2026-01-02T02:00:00Z", "officer-2", 1);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        capturedExpected.ShouldBe(1);
        capturedEvents.ShouldNotBeNull();
        capturedEvents.Count.ShouldBe(1);
        var corrected = capturedEvents[0].ShouldBeOfType<LandingCorrected>();
        corrected.VesselName.ShouldBe("KM Baru");
        corrected.CatchZoneCode.ShouldBe("712");
        corrected.CorrectedBy.ShouldBe("officer-2");
        corrected.CorrectedAtUtc.ShouldBe(_later);
        result.Value.VesselName.ShouldBe("KM Baru");
        result.Value.Version.ShouldBe(2);
        result.Value.RecordedBy.ShouldBe("officer-1");
    }

    [Fact]
    public async Task HandleAsync_WhenLandingNotFound_ReturnsNotFoundError()
    {
        var repository = Substitute.For<ILandingRepository>();
        repository.LoadAsync(Arg.Any<LandingId>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult<LandingAggregate?>(null));
        var handler = CreateHandler(repository);
        var command = new CorrectLandingCommand(_id.Value, "KM Baru", "REG-002", "Andi", "712", "2026-01-02T02:00:00Z", "officer-2", 1);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.NotFound);
        result.Errors[0].Type.ShouldBe(ErrorType.NotFound);
        await repository.DidNotReceive().AppendAsync(Arg.Any<LandingId>(), Arg.Any<long>(), Arg.Any<IReadOnlyList<IDomainEvent>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenLandingIsSealed_ReturnsSealedConflict()
    {
        var landing = RestoredLanding();
        landing.Seal("auctioneer-1", _later);
        landing.ClearDomainEvents();
        var repository = CreateRepositoryReturning(landing);
        var handler = CreateHandler(repository);
        var command = new CorrectLandingCommand(_id.Value, "KM Baru", "REG-002", "Andi", "712", "2026-01-02T02:00:00Z", "officer-2", 2);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.Sealed);
        result.Errors[0].Type.ShouldBe(ErrorType.Conflict);
        await repository.DidNotReceive().AppendAsync(Arg.Any<LandingId>(), Arg.Any<long>(), Arg.Any<IReadOnlyList<IDomainEvent>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WithStaleExpectedVersion_ReturnsVersionConflict()
    {
        var repository = CreateRepositoryReturning(RestoredLanding());
        var handler = CreateHandler(repository);
        var command = new CorrectLandingCommand(_id.Value, "KM Baru", "REG-002", "Andi", "712", "2026-01-02T02:00:00Z", "officer-2", 99);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.VersionConflict);
        result.Errors[0].Type.ShouldBe(ErrorType.Conflict);
        await repository.DidNotReceive().AppendAsync(Arg.Any<LandingId>(), Arg.Any<long>(), Arg.Any<IReadOnlyList<IDomainEvent>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WithIdenticalValues_SucceedsWithoutAppending()
    {
        var repository = CreateRepositoryReturning(RestoredLanding());
        var handler = CreateHandler(repository);
        var command = new CorrectLandingCommand(_id.Value, " KM Sinar ", "REG-001", "Budi", "571", "2026-01-02T10:00:00+07:00", "officer-2", 1);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Version.ShouldBe(1);
        await repository.DidNotReceive().AppendAsync(Arg.Any<LandingId>(), Arg.Any<long>(), Arg.Any<IReadOnlyList<IDomainEvent>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WithInvalidCommand_ReturnsValidationErrorsWithoutLoading()
    {
        var repository = Substitute.For<ILandingRepository>();
        var handler = CreateHandler(repository);
        var command = new CorrectLandingCommand(Guid.Empty, "", "REG-001", "Budi", "571", "2026-01-02T03:00:00Z", "", 0);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(e => e.Code).ShouldContain(LandingErrorCodes.IdRequired);
        result.Errors.Select(e => e.Code).ShouldContain(LandingErrorCodes.VesselNameRequired);
        result.Errors.Select(e => e.Code).ShouldContain(LandingErrorCodes.CorrectedByRequired);
        result.Errors.ShouldAllBe(e => e.Type == ErrorType.Validation);
        await repository.DidNotReceive().LoadAsync(Arg.Any<LandingId>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenAppendReportsConflict_ReturnsFailure()
    {
        var repository = CreateRepositoryReturning(RestoredLanding());
        repository.AppendAsync(Arg.Any<LandingId>(), Arg.Any<long>(), Arg.Any<IReadOnlyList<IDomainEvent>>(), Arg.Any<CancellationToken>())
            .Returns(Result<long>.Failure(Error.Conflict(LandingErrorCodes.VersionConflict, "The landing was changed after the expected version.")));
        var handler = CreateHandler(repository);
        var command = new CorrectLandingCommand(_id.Value, "KM Baru", "REG-002", "Andi", "712", "2026-01-02T02:00:00Z", "officer-2", 1);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.VersionConflict);
    }

    private static ILandingRepository CreateRepositoryReturning(LandingAggregate landing)
    {
        var repository = Substitute.For<ILandingRepository>();
        repository.LoadAsync(Arg.Any<LandingId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<LandingAggregate?>(landing));
        return repository;
    }

    private static CorrectLandingHandler CreateHandler(ILandingRepository repository)
    {
        var timeProvider = new FakeTimeProvider(_later);
        return new CorrectLandingHandler(repository, new CorrectLandingValidator(timeProvider), timeProvider);
    }

    private static LandingAggregate RestoredLanding()
    {
        var declaration = LandingDeclaration.TryCreate("KM Sinar", "REG-001", "Budi", "571", "2026-01-02T03:00:00Z", _now).Value;
        var landing = LandingAggregate.Record(_id, declaration, "officer-1", _now).Value;
        landing.ClearDomainEvents();
        return landing;
    }
}
