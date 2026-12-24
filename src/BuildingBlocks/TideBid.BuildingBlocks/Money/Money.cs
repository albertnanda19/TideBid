using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace TideBid.BuildingBlocks.Money;

[SuppressMessage("Naming", "CA1724:Type names should not match namespaces", Justification = "Money is the canonical name of the shared money value object.")]
public readonly record struct Money
{
    private Money(long amountRupiah)
    {
        AmountRupiah = amountRupiah;
    }

    public long AmountRupiah { get; }

    public static Money Zero => new(0);

    public static Money FromRupiah(long amountRupiah)
    {
        if (amountRupiah < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amountRupiah), "Money amount cannot be negative.");
        }

        return new Money(amountRupiah);
    }

    public override string ToString() => AmountRupiah.ToString(CultureInfo.InvariantCulture);
}
