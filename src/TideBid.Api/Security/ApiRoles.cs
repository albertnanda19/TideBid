namespace TideBid.Api.Security;

internal static class ApiRoles
{
    public const string Fisher = "fisher";

    public const string Officer = "officer";

    public const string Auctioneer = "auctioneer";

    public const string Buyer = "buyer";

    public const string Admin = "admin";

    public const string OfficerOrAdmin = "officer-or-admin";

    public const string AuctioneerOrAdmin = "auctioneer-or-admin";

    public const string OfficerAuctioneerOrAdmin = "officer-auctioneer-or-admin";
}
