namespace TideBid.Api.Persistence;

internal sealed class MartenOptions
{
    public const string SectionName = "Marten";

    public const string LandingSchemaName = "landing";

    public const string WalletSchemaName = "wallet";

    public string EventsSchemaName { get; set; } = "events";

    public string WolverineSchemaName { get; set; } = "wolverine";
}
