using Microsoft.Extensions.Configuration;

namespace TideBid.Landing.Infrastructure;

public sealed class LotLabelOptions
{
    public const string SectionName = "LotLabel";

    public const string DefaultTimeZoneId = "Asia/Jakarta";

    public LotLabelOptions(string? timeZoneId)
    {
        TimeZoneId = timeZoneId;
    }

    public string? TimeZoneId { get; }

    public static LotLabelOptions FromConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return new LotLabelOptions(configuration[$"{SectionName}:TimeZone"]);
    }
}
