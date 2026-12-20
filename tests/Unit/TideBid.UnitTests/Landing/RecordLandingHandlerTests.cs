using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using TideBid.BuildingBlocks.Domain;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Application.RecordLanding;
using TideBid.Landing.Contracts.Landings;
using TideBid.Landing.Domain.Landings;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-01")]
public sealed class RecordLandingHandlerTests
{
    private static readonly DateTimeOffset _now = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task HandleAsync_WithValidCommand_AppendsRecordedEventAndReturnsResponse()
    {
        var repository = Substitute.For<ILandingRepository>();
        LandingId capturedId = default;
        IReadOnlyList<IDomainEvent>? capturedEvents = default;
        long capturedExpected = -1;
        repository.AppendAsync(Arg.Any<LandingId>(), Arg.Any<long>(), Arg.Any<IReadOnlyList<IDomainEvent>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                capturedId = call.ArgAt<LandingId>(0);
                capturedExpected = call.ArgAt<long>(1);
                capturedEvents = call.ArgAt<IReadOnlyList<IDomainEvent>>(2);
                return Result<long>.Success(capturedExpected + capturedEvents.Count);
            });
        var handler = CreateHandler(repository);
        var command = new RecordLandingCommand("  KM Sinar ", " REG-001", " Budi ", " 571 ", "2026-01-02T10:00:00+07:00", "officer-1");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.LandingId.ShouldBe(capturedId.Value);
        capturedId.Value.ShouldNotBe(Guid.Empty);
        capturedId.Value.ToString()[14].ShouldBe('7');
        capturedExpected.ShouldBe(0);
        capturedEvents.ShouldNotBeNull();
        capturedEvents.Count.ShouldBe(1);
        var recorded = capturedEvents[0].ShouldBeOfType<LandingRecorded>();
        recorded.VesselName.ShouldBe("KM Sinar");
        recorded.VesselRegistrationNumber.ShouldBe("REG-001");
        recorded.SkipperName.ShouldBe("Budi");
        recorded.CatchZoneCode.ShouldBe("571");
        recorded.LandedAtUtc.ShouldBe(new DateTimeOffset(2026, 1, 2, 3, 0, 0, TimeSpan.Zero));
        recorded.RecordedAtUtc.ShouldBe(_now);
        recorded.RecordedBy.ShouldBe("officer-1");
        result.Value.VesselName.ShouldBe("KM Sinar");
        result.Value.LandedAtUtc.ShouldBe(new DateTimeOffset(2026, 1, 2, 3, 0, 0, TimeSpan.Zero));
        result.Value.RecordedAtUtc.ShouldBe(_now);
        result.Value.RecordedBy.ShouldBe("officer-1");
        result.Value.IsSealed.ShouldBeFalse();
        result.Value.Version.ShouldBe(1);
    }

    [Fact]
    public async Task HandleAsync_WithMultipleInvalidFields_ReturnsAllValidationErrorsWithoutAppending()
    {
        var repository = Substitute.For<ILandingRepository>();
        var handler = CreateHandler(repository);
        var command = new RecordLandingCommand("", "REG-001", "Budi", "999", "2026-01-02T05:00:00Z", " ");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(e => e.Code).ShouldBe(
        [
            LandingErrorCodes.VesselNameRequired,
            LandingErrorCodes.CatchZoneUnsupported,
            LandingErrorCodes.LandedAtInFuture,
            LandingErrorCodes.RecordedByRequired,
        ]);
        result.Errors.ShouldAllBe(e => e.Type == ErrorType.Validation);
        await repository.DidNotReceive().AppendAsync(Arg.Any<LandingId>(), Arg.Any<long>(), Arg.Any<IReadOnlyList<IDomainEvent>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WithMissingOffset_ReturnsValidationErrorWithoutAppending()
    {
        var repository = Substitute.For<ILandingRepository>();
        var handler = CreateHandler(repository);
        var command = new RecordLandingCommand("KM Sinar", "REG-001", "Budi", "571", "2026-01-02T03:00:00", "officer-1");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Count.ShouldBe(1);
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.LandedAtMissingOffset);
        await repository.DidNotReceive().AppendAsync(Arg.Any<LandingId>(), Arg.Any<long>(), Arg.Any<IReadOnlyList<IDomainEvent>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenAppendReportsConflict_ReturnsFailureWithoutException()
    {
        var repository = Substitute.For<ILandingRepository>();
        repository.AppendAsync(Arg.Any<LandingId>(), Arg.Any<long>(), Arg.Any<IReadOnlyList<IDomainEvent>>(), Arg.Any<CancellationToken>())
            .Returns(Result<long>.Failure(Error.Conflict(LandingErrorCodes.VersionConflict, "The landing was changed after the expected version.")));
        var handler = CreateHandler(repository);
        var command = new RecordLandingCommand("KM Sinar", "REG-001", "Budi", "571", "2026-01-02T03:00:00Z", "officer-1");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.VersionConflict);
        result.Errors[0].Type.ShouldBe(ErrorType.Conflict);
    }

    private static RecordLandingHandler CreateHandler(ILandingRepository repository)
    {
        var timeProvider = new FakeTimeProvider(_now);
        return new RecordLandingHandler(repository, new RecordLandingValidator(timeProvider), timeProvider);
    }
}
