using System.Diagnostics.CodeAnalysis;
using Shouldly;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Domain.Landings;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-01")]
public sealed class SkipperTests
{
    [Fact]
    public void TryCreate_WithValidName_TrimsAndSucceeds()
    {
        var result = Skipper.TryCreate("  Budi Santoso  ");

        result.IsSuccess.ShouldBeTrue();
        result.Value.Name.ShouldBe("Budi Santoso");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \t ")]
    public void TryCreate_WithMissingName_ReturnsRequiredError(string? name)
    {
        var result = Skipper.TryCreate(name);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Count.ShouldBe(1);
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.SkipperNameRequired);
        result.Errors[0].Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void TryCreate_WithNameTooLong_ReturnsTooLongError()
    {
        var result = Skipper.TryCreate(new string('B', Skipper.MaxNameLength + 1));

        result.IsFailure.ShouldBeTrue();
        result.Errors.ShouldContain(e => e.Code == LandingErrorCodes.SkipperNameTooLong);
    }

    [Fact]
    public void TryCreate_WithControlCharacterInName_ReturnsInvalidCharactersError()
    {
        var result = Skipper.TryCreate("Budi\u001fSantoso");

        result.IsFailure.ShouldBeTrue();
        result.Errors.ShouldContain(e => e.Code == LandingErrorCodes.SkipperNameInvalidCharacters);
    }

    [Fact]
    public void TryCreate_WithTooLongNameContainingControl_ReturnsBothErrors()
    {
        string name = new string('B', Skipper.MaxNameLength) + "\u0002x";
        var result = Skipper.TryCreate(name);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Count.ShouldBe(2);
        result.Errors.Select(e => e.Code).ShouldContain(LandingErrorCodes.SkipperNameTooLong);
        result.Errors.Select(e => e.Code).ShouldContain(LandingErrorCodes.SkipperNameInvalidCharacters);
    }
}
