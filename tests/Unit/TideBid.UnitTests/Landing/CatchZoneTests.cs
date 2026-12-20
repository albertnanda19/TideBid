using System.Diagnostics.CodeAnalysis;
using Shouldly;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Domain.Landings;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-01")]
public sealed class CatchZoneTests
{
    [Theory]
    [InlineData("571")]
    [InlineData("572")]
    [InlineData("573")]
    [InlineData("711")]
    [InlineData("712")]
    [InlineData("713")]
    [InlineData("714")]
    [InlineData("715")]
    [InlineData("716")]
    [InlineData("717")]
    [InlineData("718")]
    public void TryCreate_WithSupportedCode_Succeeds(string code)
    {
        var result = CatchZone.TryCreate(code);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.ShouldBe(code);
    }

    [Fact]
    public void All_ContainsExactlyTheElevenSupportedCodes()
    {
        CatchZone.All.Count.ShouldBe(11);
        CatchZone.All.Select(z => z.Value).ShouldBe(["571", "572", "573", "711", "712", "713", "714", "715", "716", "717", "718"]);
    }

    [Fact]
    public void TryCreate_WithSurroundingSpaces_TrimsAndSucceeds()
    {
        var result = CatchZone.TryCreate("  571  ");

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(CatchZone.Wpp571);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("999")]
    [InlineData("57")]
    [InlineData("5711")]
    [InlineData("WPP-571")]
    [InlineData("57a")]
    public void TryCreate_WithUnsupportedCode_ReturnsUnsupportedError(string? code)
    {
        var result = CatchZone.TryCreate(code);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Count.ShouldBe(1);
        result.Errors[0].Code.ShouldBe(LandingErrorCodes.CatchZoneUnsupported);
        result.Errors[0].Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void TryCreate_WithSupportedCodes_ReturnsNamedInstances()
    {
        CatchZone.TryCreate("571").Value.ShouldBe(CatchZone.Wpp571);
        CatchZone.TryCreate("572").Value.ShouldBe(CatchZone.Wpp572);
        CatchZone.TryCreate("573").Value.ShouldBe(CatchZone.Wpp573);
        CatchZone.TryCreate("711").Value.ShouldBe(CatchZone.Wpp711);
        CatchZone.TryCreate("712").Value.ShouldBe(CatchZone.Wpp712);
        CatchZone.TryCreate("713").Value.ShouldBe(CatchZone.Wpp713);
        CatchZone.TryCreate("714").Value.ShouldBe(CatchZone.Wpp714);
        CatchZone.TryCreate("715").Value.ShouldBe(CatchZone.Wpp715);
        CatchZone.TryCreate("716").Value.ShouldBe(CatchZone.Wpp716);
        CatchZone.TryCreate("717").Value.ShouldBe(CatchZone.Wpp717);
        CatchZone.TryCreate("718").Value.ShouldBe(CatchZone.Wpp718);
        CatchZone.Wpp571.ToString().ShouldBe("571");
    }
}
