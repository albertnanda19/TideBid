using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TideBid.BuildingBlocks.Results;

namespace TideBid.Api.Errors;

internal static class ProblemDetailsFactory
{
    private const string TraceIdExtensionKey = "traceId";

    private const string CodeExtensionKey = "code";

    private const string ErrorsExtensionKey = "errors";

    private const string UnhandledExceptionCode = "Server.UnhandledException";

    public static ProblemDetails Create(HttpContext httpContext, int statusCode, string detail, string? code = null)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentException.ThrowIfNullOrWhiteSpace(detail);

        var problem = new ProblemDetails
        {
            Type = $"https://httpstatuses.com/{statusCode}",
            Title = TitleForStatus(statusCode),
            Status = statusCode,
            Detail = detail,
            Instance = httpContext.Request.Path.Value
        };
        problem.Extensions[TraceIdExtensionKey] = Activity.Current?.Id ?? httpContext.TraceIdentifier;
        if (!string.IsNullOrWhiteSpace(code))
        {
            problem.Extensions[CodeExtensionKey] = code;
        }

        return problem;
    }

    public static ProblemDetails CreateFromErrors(HttpContext httpContext, IReadOnlyList<Error> errors)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(errors);
        if (errors.Count == 0)
        {
            throw new ArgumentException("A problem result requires at least one error.", nameof(errors));
        }

        var firstError = errors[0];
        int statusCode = StatusCodeFor(firstError.Type);
        var problem = Create(httpContext, statusCode, firstError.Message, firstError.Code);
        if (errors.Count > 1)
        {
            problem.Extensions[ErrorsExtensionKey] = errors
                .GroupBy(error => error.Code, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Select(error => error.Message).ToArray(), StringComparer.Ordinal);
        }

        return problem;
    }

    public static ProblemDetails CreateUnhandled(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        return Create(httpContext, StatusCodes.Status500InternalServerError, "An unexpected error occurred.", UnhandledExceptionCode);
    }

    public static string DetailForStatus(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => "The request is invalid.",
        StatusCodes.Status401Unauthorized => "Authentication is required.",
        StatusCodes.Status403Forbidden => "Access is denied.",
        StatusCodes.Status404NotFound => "The requested resource was not found.",
        StatusCodes.Status405MethodNotAllowed => "The method is not allowed for this resource.",
        StatusCodes.Status408RequestTimeout => "The request timed out.",
        StatusCodes.Status409Conflict => "The request conflicts with the current state.",
        StatusCodes.Status413RequestEntityTooLarge => "The request body is too large.",
        StatusCodes.Status415UnsupportedMediaType => "The request content type is not supported.",
        StatusCodes.Status422UnprocessableEntity => "The request could not be processed.",
        StatusCodes.Status428PreconditionRequired => "A precondition header is required.",
        StatusCodes.Status429TooManyRequests => "Too many requests.",
        StatusCodes.Status431RequestHeaderFieldsTooLarge => "The request headers are too large.",
        _ => "An unexpected error occurred."
    };

    public static string CodeForStatus(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => "Request.BadRequest",
        StatusCodes.Status401Unauthorized => "Request.Unauthenticated",
        StatusCodes.Status403Forbidden => "Request.Forbidden",
        StatusCodes.Status404NotFound => "Request.NotFound",
        StatusCodes.Status405MethodNotAllowed => "Request.MethodNotAllowed",
        StatusCodes.Status408RequestTimeout => "Request.Timeout",
        StatusCodes.Status409Conflict => "Request.Conflict",
        StatusCodes.Status413RequestEntityTooLarge => "Request.BodyTooLarge",
        StatusCodes.Status415UnsupportedMediaType => "Request.UnsupportedMediaType",
        StatusCodes.Status422UnprocessableEntity => "Request.UnprocessableEntity",
        StatusCodes.Status428PreconditionRequired => "Request.PreconditionRequired",
        StatusCodes.Status429TooManyRequests => "RateLimit.Exceeded",
        StatusCodes.Status431RequestHeaderFieldsTooLarge => "Request.HeadersTooLarge",
        >= 500 => UnhandledExceptionCode,
        _ => "Request.UnexpectedStatus"
    };

    private static int StatusCodeFor(ErrorType errorType) => errorType switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status500InternalServerError
    };

    private static string TitleForStatus(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => "Bad Request",
        StatusCodes.Status401Unauthorized => "Unauthorized",
        StatusCodes.Status403Forbidden => "Forbidden",
        StatusCodes.Status404NotFound => "Not Found",
        StatusCodes.Status405MethodNotAllowed => "Method Not Allowed",
        StatusCodes.Status408RequestTimeout => "Request Timeout",
        StatusCodes.Status409Conflict => "Conflict",
        StatusCodes.Status413RequestEntityTooLarge => "Payload Too Large",
        StatusCodes.Status415UnsupportedMediaType => "Unsupported Media Type",
        StatusCodes.Status422UnprocessableEntity => "Unprocessable Entity",
        StatusCodes.Status428PreconditionRequired => "Precondition Required",
        StatusCodes.Status429TooManyRequests => "Too Many Requests",
        StatusCodes.Status431RequestHeaderFieldsTooLarge => "Request Header Fields Too Large",
        StatusCodes.Status500InternalServerError => "Internal Server Error",
        _ => "Unexpected Error"
    };
}
