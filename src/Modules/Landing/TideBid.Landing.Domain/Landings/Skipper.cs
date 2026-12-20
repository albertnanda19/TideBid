using TideBid.BuildingBlocks.Results;

namespace TideBid.Landing.Domain.Landings;

public readonly record struct Skipper
{
    public const int MaxNameLength = 100;

    private Skipper(string name)
    {
        Name = name;
    }

    public string Name { get; }

    public static Result<Skipper> TryCreate(string? name)
    {
        var errors = ValidateName(name);
        if (errors.Count > 0)
        {
            return Result<Skipper>.Failure(errors);
        }

        string validName = name?.Trim() ?? string.Empty;
        return Result<Skipper>.Success(new Skipper(validName));
    }

    internal static Skipper FromValidated(string name) => new(name);

    internal static IReadOnlyList<Error> ValidateName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return [Error.Validation(LandingErrorCodes.SkipperNameRequired, "Skipper name is required.")];
        }

        string trimmed = name.Trim();
        var errors = new List<Error>();
        if (trimmed.Length > MaxNameLength)
        {
            errors.Add(Error.Validation(LandingErrorCodes.SkipperNameTooLong, $"Skipper name must be at most {MaxNameLength} characters."));
        }

        if (trimmed.Any(char.IsControl))
        {
            errors.Add(Error.Validation(LandingErrorCodes.SkipperNameInvalidCharacters, "Skipper name must not contain control characters."));
        }

        return errors;
    }
}
