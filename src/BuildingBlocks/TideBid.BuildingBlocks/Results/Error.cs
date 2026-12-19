using System.Diagnostics.CodeAnalysis;

namespace TideBid.BuildingBlocks.Results;

[SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "The Error name is required by the shared result contract and this project targets C# only.")]
public sealed record Error
{
    private Error(string code, string message, ErrorType type)
    {
        Code = code;
        Message = message;
        Type = type;
    }

    public string Code { get; }

    public string Message { get; }

    public ErrorType Type { get; }

    public static Error Validation(string code, string message) => new(RequireText(code, nameof(code)), RequireText(message, nameof(message)), ErrorType.Validation);

    public static Error Unauthorized(string code, string message) => new(code, RequireText(message, nameof(message)), ErrorType.Unauthorized);

    public static Error Forbidden(string code, string message) => new(code, RequireText(message, nameof(message)), ErrorType.Forbidden);

    public static Error NotFound(string code, string message) => new(code, RequireText(message, nameof(message)), ErrorType.NotFound);

    public static Error Conflict(string code, string message) => new(code, RequireText(message, nameof(message)), ErrorType.Conflict);

    public static Error Failure(string code, string message) => new(code, RequireText(message, nameof(message)), ErrorType.Failure);

    private static string RequireText(string value, string paramName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);
        return value;
    }
}
