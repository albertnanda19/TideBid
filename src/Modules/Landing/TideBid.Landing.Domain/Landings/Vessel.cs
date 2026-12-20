using TideBid.BuildingBlocks.Results;

namespace TideBid.Landing.Domain.Landings;

public readonly record struct Vessel
{
    public const int MaxNameLength = 100;

    public const int MaxRegistrationNumberLength = 50;

    private Vessel(string name, string registrationNumber)
    {
        Name = name;
        RegistrationNumber = registrationNumber;
    }

    public string Name { get; }

    public string RegistrationNumber { get; }

    public static Result<Vessel> TryCreate(string? name, string? registrationNumber)
    {
        var errors = new List<Error>();
        errors.AddRange(ValidateName(name));
        errors.AddRange(ValidateRegistrationNumber(registrationNumber));
        if (errors.Count > 0)
        {
            return Result<Vessel>.Failure(errors);
        }

        string validName = name?.Trim() ?? string.Empty;
        string validRegistrationNumber = registrationNumber?.Trim() ?? string.Empty;
        return Result<Vessel>.Success(new Vessel(validName, validRegistrationNumber));
    }

    internal static Vessel FromValidated(string name, string registrationNumber) => new(name, registrationNumber);

    internal static IReadOnlyList<Error> ValidateName(string? name)
    {
        return ValidateText(
            name,
            MaxNameLength,
            LandingErrorCodes.VesselNameRequired,
            LandingErrorCodes.VesselNameTooLong,
            LandingErrorCodes.VesselNameInvalidCharacters,
            "Vessel name");
    }

    internal static IReadOnlyList<Error> ValidateRegistrationNumber(string? registrationNumber)
    {
        return ValidateText(
            registrationNumber,
            MaxRegistrationNumberLength,
            LandingErrorCodes.VesselRegistrationNumberRequired,
            LandingErrorCodes.VesselRegistrationNumberTooLong,
            LandingErrorCodes.VesselRegistrationNumberInvalidCharacters,
            "Vessel registration number");
    }

    private static List<Error> ValidateText(
        string? value,
        int maxLength,
        string requiredCode,
        string tooLongCode,
        string invalidCharactersCode,
        string displayName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return [Error.Validation(requiredCode, $"{displayName} is required.")];
        }

        string trimmed = value.Trim();
        var errors = new List<Error>();
        if (trimmed.Length > maxLength)
        {
            errors.Add(Error.Validation(tooLongCode, $"{displayName} must be at most {maxLength} characters."));
        }

        if (trimmed.Any(char.IsControl))
        {
            errors.Add(Error.Validation(invalidCharactersCode, $"{displayName} must not contain control characters."));
        }

        return errors;
    }
}
