using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Time.Testing;
using Shouldly;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Domain.Landings;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-01")]
public sealed class LandedAtTests
{
    private static readonly DateTimeOffset _now = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TryCreate_WithZuluTime_SucceedsInUtc()
    {
        var result = LandedAt.TryCreate("2026-01-02T03:00:00Z", _now);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.ShouldBe(new DateTimeOffset(2026, 1, 2, 3, 0, 0, TimeSpan.Zero));
        result.Value.Value.Offset.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void TryCreate_WithPositiveOffset_ConvertsToUtc()
    {
        var result = LandedAt.TryCreate("2026-01-02T10:00:00+07:00", _now);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.ShouldBe(new DateTimeOffset(2026, 1, 2, 3, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void TryCreate_WithNegativeOffset_ConvertsToUtc()
    {
        var result = LandedAt.TryCreate("2026-01-01T23:30:00-02:00", _now);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.ShouldBe(new DateTimeOffset(2026, 1, 2, 1, 30, 0, TimeSpan.Zero));
    }

    [Fact]
    public void TryCreate_WithTimeEqualToNow_Succeeds()
    {
        var timeProvider = new FakeTimeProvider(_now);

        var result = LandedAt.TryCreate("2026-01-02T04:00:00Z", timeProvider.GetUtcNow());

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void TryCreate_WithTimeOneTickAfterNow_ReturnsInFutureError()
    {
        var timeProvider = new FakeTimeProvider(_now);
        string raw = _now.AddTicks(1).ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ", System.Globalization.CultureInfo.InvariantCulture);

        var result = LandedAt.TryCreate(raw, timeProvider.GetUtcNow());

        result.IsFailure.ShouldBeTrue();
        result.Errors.Count.ShouldBe(1);
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.LandedAtInFuture);
        result.Errors[0].Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void TryCreate_WithOffsetTimeAfterNowInUtc_ReturnsInFutureError()
    {
        var result = LandedAt.TryCreate("2026-01-02T12:00:00+07:00", _now);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.LandedAtInFuture);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryCreate_WithMissingValue_ReturnsRequiredError(string? raw)
    {
        var result = LandedAt.TryCreate(raw, _now);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Count.ShouldBe(1);
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.LandedAtRequired);
    }

    [Theory]
    [InlineData("2026-01-02T03:00:00")]
    [InlineData("2026-01-02 03:00:00")]
    [InlineData("2026-01-02")]
    public void TryCreate_WithoutOffsetDesignator_ReturnsMissingOffsetError(string raw)
    {
        var result = LandedAt.TryCreate(raw, _now);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Count.ShouldBe(1);
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.LandedAtMissingOffset);
    }

    [Theory]
    [InlineData("not-a-time")]
    [InlineData("2026-13-02T03:00:00Z")]
    [InlineData("2026-01-02T99:00:00Z")]
    [InlineData("2026-01-02T03:00:00+99:00")]
    public void TryCreate_WithUnparseableValue_ReturnsInvalidFormatError(string raw)
    {
        var result = LandedAt.TryCreate(raw, _now);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Count.ShouldBe(1);
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.LandedAtInvalidFormat);
    }

    [Fact]
    public void TryCreate_WithControlCharacter_ReturnsInvalidFormatError()
    {
        var result = LandedAt.TryCreate("2026-01-02T03:00:00\u0001Z", _now);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.LandedAtInvalidFormat);
    }

    [Fact]
    public void TryCreate_WithSurroundingSpaces_TrimsAndSucceeds()
    {
        var result = LandedAt.TryCreate("  2026-01-02T03:00:00Z  ", _now);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void TryCreate_AfterFakeTimeAdvances_FutureBoundaryMoves()
    {
        var timeProvider = new FakeTimeProvider(_now);
        var before = LandedAt.TryCreate("2026-01-02T05:00:00Z", timeProvider.GetUtcNow());
        timeProvider.Advance(TimeSpan.FromHours(1));
        var after = LandedAt.TryCreate("2026-01-02T05:00:00Z", timeProvider.GetUtcNow());

        before.IsFailure.ShouldBeTrue();
        after.IsSuccess.ShouldBeTrue();
    }
}
