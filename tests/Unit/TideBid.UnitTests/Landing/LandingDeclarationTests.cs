using System.Diagnostics.CodeAnalysis;
using Shouldly;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Domain.Landings;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-01")]
public sealed class LandingDeclarationTests
{
    private static readonly DateTimeOffset _now = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TryCreate_WithValidValues_BuildsNormalizedDeclaration()
    {
        var result = LandingDeclaration.TryCreate(
            "  KM Sinar ",
            " REG-001",
            " Budi ",
            " 571 ",
            "2026-01-02T10:00:00+07:00",
            _now);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Vessel.Name.ShouldBe("KM Sinar");
        result.Value.Vessel.RegistrationNumber.ShouldBe("REG-001");
        result.Value.Skipper.Name.ShouldBe("Budi");
        result.Value.CatchZone.ShouldBe(CatchZone.Wpp571);
        result.Value.LandedAt.Value.ShouldBe(new DateTimeOffset(2026, 1, 2, 3, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void TryCreate_WithAllFieldsInvalid_ReturnsAllErrorsTogetherInFieldOrder()
    {
        var result = LandingDeclaration.TryCreate(
            "",
            new string('R', Vessel.MaxRegistrationNumberLength + 1),
            "   ",
            "999",
            "2026-01-02T03:00:00",
            _now);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(e => e.Code).ShouldBe(
        [
            LandingErrorCodes.VesselNameRequired,
            LandingErrorCodes.VesselRegistrationNumberTooLong,
            LandingErrorCodes.SkipperNameRequired,
            LandingErrorCodes.CatchZoneUnsupported,
            LandingErrorCodes.LandedAtMissingOffset,
        ]);
        result.Errors.ShouldAllBe(e => e.Type == ErrorType.Validation);
    }

    [Fact]
    public void TryCreate_WithFutureLandedAt_ReturnsInFutureError()
    {
        var result = LandingDeclaration.TryCreate(
            "KM Sinar",
            "REG-001",
            "Budi",
            "571",
            "2026-01-02T05:00:00Z",
            _now);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Count.ShouldBe(1);
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.LandedAtInFuture);
    }
}
