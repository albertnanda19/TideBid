using System.Diagnostics.CodeAnalysis;
using Shouldly;
using TideBid.Landing.Domain.Lots;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-02")]
public sealed class SpeciesTests
{
    [Theory]
    [InlineData("SKJ", "Skipjack Tuna", "Katsuwonus pelamis")]
    [InlineData("YFT", "Yellowfin Tuna", "Thunnus albacares")]
    [InlineData("BET", "Bigeye Tuna", "Thunnus obesus")]
    [InlineData("KAW", "Kawakawa", "Euthynnus affinis")]
    [InlineData("LOT", "Longtail Tuna", "Thunnus tonggol")]
    [InlineData("FRI", "Frigate Tuna", "Auxis thazard")]
    [InlineData("COM", "Narrow-Barred Spanish Mackerel", "Scomberomorus commerson")]
    [InlineData("RAG", "Indian Mackerel", "Rastrelliger kanagurta")]
    [InlineData("RUS", "Indian Scad", "Decapterus russelli")]
    public void TryCreate_WithSupportedCode_ReturnsSpeciesWithNames(string code, string englishName, string scientificName)
    {
        var result = Species.TryCreate(code);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Code.ShouldBe(code);
        result.Value.EnglishName.ShouldBe(englishName);
        result.Value.ScientificName.ShouldBe(scientificName);
    }

    [Fact]
    public void TryCreate_WithTrimmedLowercaseCode_NormalizesToUppercase()
    {
        var result = Species.TryCreate("  yft ");

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(Species.YellowfinTuna);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryCreate_WithMissingCode_ReturnsSpeciesRequired(string? code)
    {
        var result = Species.TryCreate(code);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Count.ShouldBe(1);
        result.Errors[0].Code.ShouldBe(LotErrorCodes.SpeciesRequired);
    }

    [Theory]
    [InlineData("XXX")]
    [InlineData("SK")]
    [InlineData("SKJJ")]
    public void TryCreate_WithUnsupportedCode_ReturnsSpeciesUnsupported(string code)
    {
        var result = Species.TryCreate(code);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.SpeciesUnsupported);
    }

    [Fact]
    public void All_ContainsExactlyNineSpecies()
    {
        Species.All.Count.ShouldBe(9);
    }
}
