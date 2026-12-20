using System.Diagnostics.CodeAnalysis;
using Shouldly;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Domain.Landings;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-01")]
public sealed class VesselTests
{
    [Fact]
    public void TryCreate_WithValidValues_TrimsAndSucceeds()
    {
        var result = Vessel.TryCreate("  KM Sinar  ", "  REG-001  ");

        result.IsSuccess.ShouldBeTrue();
        result.Value.Name.ShouldBe("KM Sinar");
        result.Value.RegistrationNumber.ShouldBe("REG-001");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryCreate_WithMissingName_ReturnsRequiredError(string? name)
    {
        var result = Vessel.TryCreate(name, "REG-001");

        result.IsFailure.ShouldBeTrue();
        result.Errors.Count.ShouldBe(1);
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.VesselNameRequired);
        result.Errors[0].Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void TryCreate_WithNameTooLong_ReturnsTooLongError()
    {
        var result = Vessel.TryCreate(new string('A', Vessel.MaxNameLength + 1) + "  ", "REG-001");

        result.IsFailure.ShouldBeTrue();
        result.Errors.ShouldContain(e => e.Code == LandingErrorCodes.VesselNameTooLong);
    }

    [Fact]
    public void TryCreate_WithNameExactlyAtMaxLength_Succeeds()
    {
        var result = Vessel.TryCreate(new string('A', Vessel.MaxNameLength), "REG-001");

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void TryCreate_WithControlCharacterInName_ReturnsInvalidCharactersError()
    {
        var result = Vessel.TryCreate("KM\u0001Sinar", "REG-001");

        result.IsFailure.ShouldBeTrue();
        result.Errors.ShouldContain(e => e.Code == LandingErrorCodes.VesselNameInvalidCharacters);
    }

    [Fact]
    public void TryCreate_WithMissingRegistrationNumber_ReturnsRequiredError()
    {
        var result = Vessel.TryCreate("KM Sinar", "   ");

        result.IsFailure.ShouldBeTrue();
        result.Errors.Count.ShouldBe(1);
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.VesselRegistrationNumberRequired);
    }

    [Fact]
    public void TryCreate_WithRegistrationNumberTooLong_ReturnsTooLongError()
    {
        var result = Vessel.TryCreate("KM Sinar", new string('R', Vessel.MaxRegistrationNumberLength + 1));

        result.IsFailure.ShouldBeTrue();
        result.Errors.ShouldContain(e => e.Code == LandingErrorCodes.VesselRegistrationNumberTooLong);
    }

    [Fact]
    public void TryCreate_WithControlCharacterInRegistrationNumber_ReturnsInvalidCharactersError()
    {
        var result = Vessel.TryCreate("KM Sinar", "REG\u0007-001");

        result.IsFailure.ShouldBeTrue();
        result.Errors.ShouldContain(e => e.Code == LandingErrorCodes.VesselRegistrationNumberInvalidCharacters);
    }

    [Fact]
    public void TryCreate_WithBothFieldsInvalid_ReturnsAllErrorsTogether()
    {
        var result = Vessel.TryCreate("", new string('R', Vessel.MaxRegistrationNumberLength + 1));

        result.IsFailure.ShouldBeTrue();
        result.Errors.Count.ShouldBe(2);
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.VesselNameRequired);
        result.Errors[1].Code.ShouldBe(LandingErrorCodes.VesselRegistrationNumberTooLong);
    }
}
