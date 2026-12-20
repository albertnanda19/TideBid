using System.Globalization;

namespace TideBid.Api.Endpoints.Landing;

internal static class LandingETag
{
    public const string IfMatchHeaderName = "If-Match";

    public static string Format(long version) => $"\"{version.ToString(CultureInfo.InvariantCulture)}\"";

    public static bool TryParse(string? value, out long version)
    {
        version = 0;
        if (string.IsNullOrEmpty(value) || value.Length < 3 || value[0] != '"' || value[^1] != '"')
        {
            return false;
        }

        var digits = value.AsSpan(1, value.Length - 2);
        foreach (char digit in digits)
        {
            if (digit is < '0' or > '9')
            {
                return false;
            }
        }

        return long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out version);
    }
}
