using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace TideBid.Api.Errors;

internal sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    private static readonly Action<ILogger, string, Exception?> _logUnhandledException =
        LoggerMessage.Define<string>(LogLevel.Error, new EventId(1001, "UnhandledException"), "Unhandled exception while processing {RequestPath}");

    private static readonly Action<ILogger, string, int, Exception?> _logBadHttpRequest =
        LoggerMessage.Define<string, int>(LogLevel.Warning, new EventId(1002, "BadHttpRequest"), "Bad HTTP request while processing {RequestPath} with status {StatusCode}");

    private static readonly Action<ILogger, string, string, Exception?> _logTransactionalConflict =
        LoggerMessage.Define<string, string>(LogLevel.Warning, new EventId(1003, "TransactionalConflict"), "Transactional conflict while processing {RequestPath} with code {ErrorCode}");

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);
        if (exception is BadHttpRequestException badHttpRequest)
        {
            int statusCode = badHttpRequest.StatusCode is >= 400 and <= 499 ? badHttpRequest.StatusCode : StatusCodes.Status400BadRequest;
            _logBadHttpRequest(logger, httpContext.Request.Path.ToString(), statusCode, null);
            httpContext.Response.StatusCode = statusCode;
            var problem = ProblemDetailsFactory.Create(httpContext, statusCode, ProblemDetailsFactory.DetailForStatus(statusCode), ProblemDetailsFactory.CodeForStatus(statusCode));
            await TypedResults.Problem(problem).ExecuteAsync(httpContext).ConfigureAwait(false);
            return true;
        }

        if (TransactionalConflictErrorMapper.TryMap(exception, out var conflict) && conflict is not null)
        {
            _logTransactionalConflict(logger, httpContext.Request.Path.ToString(), conflict.Code, null);
            httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
            await TypedResults.Problem(ProblemDetailsFactory.CreateFromErrors(httpContext, [conflict])).ExecuteAsync(httpContext).ConfigureAwait(false);
            return true;
        }

        _logUnhandledException(logger, httpContext.Request.Path.ToString(), exception);
        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await TypedResults.Problem(ProblemDetailsFactory.CreateUnhandled(httpContext)).ExecuteAsync(httpContext).ConfigureAwait(false);
        return true;
    }
}
