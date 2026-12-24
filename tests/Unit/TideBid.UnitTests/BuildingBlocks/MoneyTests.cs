using System.Diagnostics.CodeAnalysis;
using Shouldly;
using TideBid.BuildingBlocks.Money;

namespace TideBid.UnitTests.BuildingBlocks;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "BuildingBlocks")]
[Trait("Requirement", "FR-02")]
public sealed class MoneyTests
{
    [Fact]
    public void Zero_AmountIsZero()
    {
        Money.Zero.AmountRupiah.ShouldBe(0);
    }

    [Fact]
    public void FromRupiah_WithPositiveAmount_KeepsAmount()
    {
        var money = Money.FromRupiah(150000);

        money.AmountRupiah.ShouldBe(150000);
        money.ShouldBe(Money.FromRupiah(150000));
        money.ToString().ShouldBe("150000");
    }

    [Fact]
    public void FromRupiah_WithNegativeAmount_ThrowsArgumentOutOfRangeException()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Money.FromRupiah(-1));
    }
}
