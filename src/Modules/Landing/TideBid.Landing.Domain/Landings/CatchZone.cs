using System.Collections.ObjectModel;
using TideBid.BuildingBlocks.Results;

namespace TideBid.Landing.Domain.Landings;

public readonly record struct CatchZone
{
    private static readonly ReadOnlyCollection<CatchZone> _all = new(
    [
        new("571"),
        new("572"),
        new("573"),
        new("711"),
        new("712"),
        new("713"),
        new("714"),
        new("715"),
        new("716"),
        new("717"),
        new("718"),
    ]);

    private CatchZone(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static IReadOnlyList<CatchZone> All => _all;

    public static CatchZone Wpp571 => _all[0];

    public static CatchZone Wpp572 => _all[1];

    public static CatchZone Wpp573 => _all[2];

    public static CatchZone Wpp711 => _all[3];

    public static CatchZone Wpp712 => _all[4];

    public static CatchZone Wpp713 => _all[5];

    public static CatchZone Wpp714 => _all[6];

    public static CatchZone Wpp715 => _all[7];

    public static CatchZone Wpp716 => _all[8];

    public static CatchZone Wpp717 => _all[9];

    public static CatchZone Wpp718 => _all[10];

    public static Result<CatchZone> TryCreate(string? code)
    {
        string? trimmed = code?.Trim();
        foreach (var candidate in _all)
        {
            if (string.Equals(candidate.Value, trimmed, StringComparison.Ordinal))
            {
                return Result<CatchZone>.Success(candidate);
            }
        }

        return Result<CatchZone>.Failure(Error.Validation(
            LandingErrorCodes.CatchZoneUnsupported,
            "Catch zone must be one of the supported WPP-NRI codes."));
    }

    internal static CatchZone FromValidated(string code)
    {
        var result = TryCreate(code);
        if (result.IsFailure)
        {
            throw new InvalidOperationException("Stored catch zone is not a supported WPP-NRI code.");
        }

        return result.Value;
    }

    public override string ToString() => Value;
}
