using System.Diagnostics.CodeAnalysis;
using Shouldly;
using TideBid.BuildingBlocks.Money;
using TideBid.Landing.Domain.Lots;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-02")]
public sealed class LotDeclarationTests
{
    [Fact]
    public void TryCreate_WithAllFieldsValid_ReturnsDeclaration()
    {
        var result = LotDeclaration.TryCreate("YFT", "A", 25.50m, 45000L);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Species.ShouldBe(Species.YellowfinTuna);
        result.Value.Grade.ShouldBe(LotGrade.GradeA);
        result.Value.Weight.Kilograms.ShouldBe(25.50m);
        result.Value.ReservePricePerKg.ShouldBe(Money.FromRupiah(45000L));
    }

    [Fact]
    public void TryCreate_WithAllFieldsInvalid_ReturnsAllErrorsAtOnce()
    {
        var result = LotDeclaration.TryCreate("XXX", "D", 1.234m, 0L);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe(
        [
            LotErrorCodes.SpeciesUnsupported,
            LotErrorCodes.GradeUnsupported,
            LotErrorCodes.WeightInvalidScale,
            LotErrorCodes.ReservePriceNotPositive,
        ]);
    }

    [Theory]
    [InlineData(1L)]
    [InlineData(10000000L)]
    public void TryCreate_WithReservePriceInsideBounds_ReturnsDeclaration(long reservePrice)
    {
        var result = LotDeclaration.TryCreate("SKJ", "B", 10m, reservePrice);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ReservePricePerKg.AmountRupiah.ShouldBe(reservePrice);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-5000L)]
    public void TryCreate_WithNonPositiveReservePrice_ReturnsReservePriceNotPositive(long reservePrice)
    {
        var result = LotDeclaration.TryCreate("SKJ", "B", 10m, reservePrice);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.ReservePriceNotPositive);
    }

    [Fact]
    public void TryCreate_WithReservePriceAboveMaximum_ReturnsReservePriceTooLarge()
    {
        var result = LotDeclaration.TryCreate("SKJ", "B", 10m, 10000001L);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.ReservePriceTooLarge);
    }
}
