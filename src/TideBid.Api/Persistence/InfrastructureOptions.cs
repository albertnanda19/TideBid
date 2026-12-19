namespace TideBid.Api.Persistence;

internal sealed class InfrastructureOptions
{
    public const string SectionName = "Infrastructure";

    public bool Enabled { get; set; } = true;

    public int HealthCheckTimeoutSeconds { get; set; } = 5;
}
