using TideBid.BuildingBlocks.StronglyTypedIds;

namespace TideBid.Landing.Domain.Lots;

public readonly record struct LotId(Guid Value) : IStronglyTypedId<LotId>
{
    public static LotId FromGuid(Guid value) => new(value);

    public static LotId Create(TimeProvider timeProvider) => StronglyTypedId.Create<LotId>(timeProvider);

    public static LotId Parse(string value) => StronglyTypedId.Parse<LotId>(value);

    public static bool TryParse(string? value, out LotId id) => StronglyTypedId.TryParse(value, out id);

    public static LotId Empty => StronglyTypedId.Empty<LotId>();

    public override string ToString() => Value.ToString();
}
