using Microsoft.Extensions.Configuration;

namespace TideBid.Landing.Infrastructure;

public sealed class PublicWebOptions
{
    public const string SectionName = "PublicWeb";

    public PublicWebOptions(string? baseAddress)
    {
        BaseAddress = baseAddress;
    }

    public string? BaseAddress { get; }

    public static PublicWebOptions FromConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return new PublicWebOptions(configuration[$"{SectionName}:BaseUrl"]);
    }
}
