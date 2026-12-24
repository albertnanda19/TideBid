using System.Diagnostics.CodeAnalysis;
using Shouldly;
using TideBid.Landing.Domain.Lots;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-02")]
public sealed class WeightTests
{
    [Theory]
    [InlineData("0.01")]
    [InlineData("1")]
    [InlineData("25.50")]
    [InlineData("9999.99")]
    [InlineData("10000")]
    [InlineData("10000.00")]
    public void TryCreate_WithWeightInRangeAndScale_ReturnsWeight(string raw)
    {
        decimal kilograms = decimal.Parse(raw, System.Globalization.CultureInfo.InvariantCulture);

        var result = Weight.TryCreate(kilograms);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Kilograms.ShouldBe(kilograms);
    }

    [Fact]
    public void TryCreate_WithTrailingZeroBeyondTwoPlaces_ReturnsWeight()
    {
        var result = Weight.TryCreate(1.230m);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Kilograms.ShouldBe(1.23m);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-0.01")]
    [InlineData("-100")]
    public void TryCreate_WithNonPositiveWeight_ReturnsWeightNotPositive(string raw)
    {
        decimal kilograms = decimal.Parse(raw, System.Globalization.CultureInfo.InvariantCulture);

        var result = Weight.TryCreate(kilograms);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.WeightNotPositive);
    }

    [Theory]
    [InlineData("10000.01")]
    [InlineData("25000")]
    public void TryCreate_WithWeightAboveMaximum_ReturnsWeightTooLarge(string raw)
    {
        decimal kilograms = decimal.Parse(raw, System.Globalization.CultureInfo.InvariantCulture);

        var result = Weight.TryCreate(kilograms);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.WeightTooLarge);
    }

    [Theory]
    [InlineData("0.001")]
    [InlineData("1.234")]
    [InlineData("99.999")]
    public void TryCreate_WithMoreThanTwoDecimalPlaces_ReturnsWeightInvalidScaleWithoutRounding(string raw)
    {
        decimal kilograms = decimal.Parse(raw, System.Globalization.CultureInfo.InvariantCulture);

        var result = Weight.TryCreate(kilograms);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.WeightInvalidScale);
    }
}
