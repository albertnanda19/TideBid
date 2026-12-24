using System.Collections.ObjectModel;
using TideBid.BuildingBlocks.Results;

namespace TideBid.Landing.Domain.Lots;

public readonly record struct Species
{
    private static readonly ReadOnlyCollection<Species> _all =
    [
        new("SKJ", "Skipjack Tuna", "Katsuwonus pelamis"),
        new("YFT", "Yellowfin Tuna", "Thunnus albacares"),
        new("BET", "Bigeye Tuna", "Thunnus obesus"),
        new("KAW", "Kawakawa", "Euthynnus affinis"),
        new("LOT", "Longtail Tuna", "Thunnus tonggol"),
        new("FRI", "Frigate Tuna", "Auxis thazard"),
        new("COM", "Narrow-Barred Spanish Mackerel", "Scomberomorus commerson"),
        new("RAG", "Indian Mackerel", "Rastrelliger kanagurta"),
        new("RUS", "Indian Scad", "Decapterus russelli"),
    ];

    private Species(string code, string englishName, string scientificName)
    {
        Code = code;
        EnglishName = englishName;
        ScientificName = scientificName;
    }

    public string Code { get; }

    public string EnglishName { get; }

    public string ScientificName { get; }

    public static IReadOnlyList<Species> All => _all;

    public static Species SkipjackTuna => _all[0];

    public static Species YellowfinTuna => _all[1];

    public static Species BigeyeTuna => _all[2];

    public static Species Kawakawa => _all[3];

    public static Species LongtailTuna => _all[4];

    public static Species FrigateTuna => _all[5];

    public static Species SpanishMackerel => _all[6];

    public static Species IndianMackerel => _all[7];

    public static Species IndianScad => _all[8];

    public static Result<Species> TryCreate(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return Result<Species>.Failure(Error.Validation(
                LotErrorCodes.SpeciesRequired,
                "Species code is required."));
        }

        string normalized = code.Trim().ToUpperInvariant();
        foreach (var candidate in _all)
        {
            if (string.Equals(candidate.Code, normalized, StringComparison.Ordinal))
            {
                return Result<Species>.Success(candidate);
            }
        }

        return Result<Species>.Failure(Error.Validation(
            LotErrorCodes.SpeciesUnsupported,
            "Species code must be one of the supported FAO codes."));
    }

    internal static Species FromValidated(string code)
    {
        var result = TryCreate(code);
        if (result.IsFailure)
        {
            throw new InvalidOperationException("Stored species code is not a supported FAO code.");
        }

        return result.Value;
    }

    public override string ToString() => Code;
}
