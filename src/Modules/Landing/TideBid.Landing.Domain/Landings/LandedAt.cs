using System.Globalization;
using TideBid.BuildingBlocks.Results;

namespace TideBid.Landing.Domain.Landings;

public readonly record struct LandedAt
{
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

        if (!HasOffsetDesignator(trimmed))
        {
            return DateTime.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
                ? Failure(LandingErrorCodes.LandedAtMissingOffset)
                : Failure(LandingErrorCodes.LandedAtInvalidFormat);
        }

        if (!DateTimeOffset.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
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
