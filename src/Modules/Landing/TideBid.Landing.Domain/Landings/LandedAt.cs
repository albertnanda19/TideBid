using System.Globalization;
using TideBid.BuildingBlocks.Results;

namespace TideBid.Landing.Domain.Landings;

public readonly record struct LandedAt
{
    private static readonly string[] _offsetFormats =
    [
        "yyyy-MM-ddTHH:mm:ssK",
        "yyyy-MM-ddTHH:mm:ss.FFFFFFFK",
        "yyyy-MM-ddTHH:mm:sszz",
        "yyyy-MM-ddTHH:mm:ss.FFFFFFFzz",
        "yyyy-MM-dd HH:mm:ssK",
        "yyyy-MM-dd HH:mm:ss.FFFFFFFK",
        "yyyy-MM-dd HH:mm:sszz",
        "yyyy-MM-dd HH:mm:ss.FFFFFFFzz",
    ];

    private static readonly string[] _localFormats =
    [
        "yyyy-MM-ddTHH:mm:ss",
        "yyyy-MM-ddTHH:mm:ss.FFFFFFF",
        "yyyy-MM-dd HH:mm:ss",
        "yyyy-MM-dd HH:mm:ss.FFFFFFF",
    ];

    private LandedAt(DateTimeOffset value)
    {
        Value = value;
    }

    public DateTimeOffset Value { get; }

    public static Result<LandedAt> TryCreate(string? raw, DateTimeOffset nowUtc)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return Result<LandedAt>.Failure(Error.Validation(
                LandingErrorCodes.LandedAtRequired,
                "Landed-at time is required."));
        }

        string trimmed = raw.Trim();
        if (trimmed.Any(char.IsControl))
        {
            return Failure(LandingErrorCodes.LandedAtInvalidFormat);
        }

        string normalized = NormalizeDesignatorCase(trimmed);
        if (!HasOffsetDesignator(normalized))
        {
            return DateTime.TryParseExact(normalized, _localFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var _)
                ? Failure(LandingErrorCodes.LandedAtMissingOffset)
                : Failure(LandingErrorCodes.LandedAtInvalidFormat);
        }

        if (!DateTimeOffset.TryParseExact(normalized, _offsetFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            return Failure(LandingErrorCodes.LandedAtInvalidFormat);
        }

        var utc = parsed.ToUniversalTime();
        if (utc > nowUtc.ToUniversalTime())
        {
            return Failure(LandingErrorCodes.LandedAtInFuture);
        }

        return Result<LandedAt>.Success(new LandedAt(utc));

        static Result<LandedAt> Failure(string code)
        {
            string message = code switch
            {
                LandingErrorCodes.LandedAtMissingOffset => "Landed-at time must include a UTC offset.",
                LandingErrorCodes.LandedAtInFuture => "Landed-at time must not be in the future.",
                _ => "Landed-at time must be a valid ISO 8601 date and time with a UTC offset.",
            };
            return Result<LandedAt>.Failure(Error.Validation(code, message));
        }
    }

    internal static LandedAt FromUtc(DateTimeOffset value) => new(value.ToUniversalTime());

    private static string NormalizeDesignatorCase(string value)
    {
        char[] chars = value.ToCharArray();
        for (int index = 0; index < chars.Length; index++)
        {
            if (chars[index] is 't' or 'z')
            {
                chars[index] = char.ToUpperInvariant(chars[index]);
            }
        }

        return new string(chars);
    }

    private static bool HasOffsetDesignator(string value)
    {
        if (value.EndsWith('Z') || value.EndsWith('z'))
        {
            return true;
        }

        int separator = value.LastIndexOfAny(['T', 't', ' ']);
        if (separator < 0)
        {
            return false;
        }

        string timePart = value[(separator + 1)..];
        return timePart.Contains('+', StringComparison.Ordinal) || timePart.Contains('-', StringComparison.Ordinal);
    }
}
