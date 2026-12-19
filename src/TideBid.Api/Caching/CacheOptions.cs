namespace TideBid.Api.Caching;

internal sealed class CacheOptions
{
    public const string SectionName = "Caching";

    public int MaximumPayloadBytes { get; set; } = 1024 * 1024;

    public int MaximumKeyLength { get; set; } = 900;

    public int DefaultExpirationSeconds { get; set; } = 60;

    public int LocalCacheExpirationSeconds { get; set; } = 60;

    public string InstanceName { get; set; } = "tidebid:";
}
