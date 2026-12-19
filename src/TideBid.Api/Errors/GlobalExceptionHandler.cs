using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace TideBid.Api.Errors;

internal sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    private static readonly Action<ILogger, string, Exception?> _logUnhandledException =
        LoggerMessage.Define<string>(LogLevel.Error, new EventId(1001, "UnhandledException"), "Unhandled exception while processing {RequestPath}");

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);
        _logUnhandledException(logger, httpContext.Request.Path.ToString(), exception);
        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await TypedResults.Problem(ProblemDetailsFactory.CreateUnhandled(httpContext)).ExecuteAsync(httpContext).ConfigureAwait(false);
        return true;
    }
}
