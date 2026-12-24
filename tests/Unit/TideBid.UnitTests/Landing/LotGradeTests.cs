using System.Diagnostics.CodeAnalysis;
using Shouldly;
using TideBid.Landing.Domain.Lots;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-02")]
public sealed class LotGradeTests
{
    [Theory]
    [InlineData('A')]
    [InlineData('B')]
    [InlineData('C')]
    public void TryCreate_WithSupportedGrade_ReturnsGrade(char grade)
    {
        var result = LotGrade.TryCreate(grade.ToString());

        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.ShouldBe(grade);
    }

    [Fact]
    public void TryCreate_WithLowercaseGrade_NormalizesToUppercase()
    {
        var result = LotGrade.TryCreate(" b ");

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(LotGrade.GradeB);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void TryCreate_WithMissingGrade_ReturnsGradeRequired(string? grade)
    {
        var result = LotGrade.TryCreate(grade);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Count.ShouldBe(1);
        result.Errors[0].Code.ShouldBe(LotErrorCodes.GradeRequired);
    }

    [Theory]
    [InlineData("D")]
    [InlineData("AB")]
    [InlineData("1")]
    public void TryCreate_WithUnsupportedGrade_ReturnsGradeUnsupported(string grade)
    {
        var result = LotGrade.TryCreate(grade);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.GradeUnsupported);
    }
}
