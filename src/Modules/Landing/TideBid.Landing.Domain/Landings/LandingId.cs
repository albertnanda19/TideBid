using TideBid.BuildingBlocks.StronglyTypedIds;

namespace TideBid.Landing.Domain.Landings;

public readonly record struct LandingId(Guid Value) : IStronglyTypedId<LandingId>
{
    public static LandingId FromGuid(Guid value) => new(value);

    public static LandingId Create(TimeProvider timeProvider) => StronglyTypedId.Create<LandingId>(timeProvider);

    public static LandingId Parse(string value) => StronglyTypedId.Parse<LandingId>(value);

    public static bool TryParse(string? value, out LandingId id) => StronglyTypedId.TryParse(value, out id);

    public static LandingId Empty => StronglyTypedId.Empty<LandingId>();

    public override string ToString() => Value.ToString();
}
