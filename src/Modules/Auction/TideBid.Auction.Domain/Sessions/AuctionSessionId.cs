using TideBid.BuildingBlocks.StronglyTypedIds;

namespace TideBid.Auction.Domain.Sessions;

public readonly record struct AuctionSessionId(Guid Value) : IStronglyTypedId<AuctionSessionId>
{
    public static AuctionSessionId FromGuid(Guid value) => new(value);

    public static AuctionSessionId Create(TimeProvider timeProvider) => StronglyTypedId.Create<AuctionSessionId>(timeProvider);

    public static AuctionSessionId Parse(string value) => StronglyTypedId.Parse<AuctionSessionId>(value);

    public static bool TryParse(string? value, out AuctionSessionId id) => StronglyTypedId.TryParse(value, out id);

    public static AuctionSessionId Empty => StronglyTypedId.Empty<AuctionSessionId>();

    public override string ToString() => Value.ToString();
}
