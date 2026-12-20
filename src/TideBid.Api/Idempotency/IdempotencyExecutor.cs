using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using TideBid.Api.Errors;
using TideBid.Api.Realtime;

namespace TideBid.Api.Idempotency;

[SuppressMessage("Review", "CA1031:Do not catch general exception types", Justification = "A failed store transition must release the claim and must not replace a handler response that was already produced.")]
internal sealed class IdempotencyExecutor(
    IIdempotencyStore store,
    IOptions<IdempotencyOptions> options,
    TimeProvider timeProvider,
    ILogger<IdempotencyExecutor> logger)
{
    private readonly IIdempotencyStore _store = store ?? throw new ArgumentNullException(nameof(store));

    private readonly IdempotencyOptions _options = (options ?? throw new ArgumentNullException(nameof(options))).Value;

    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    private readonly ILogger<IdempotencyExecutor> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    private static readonly Action<ILogger, string, Exception?> LogKeyReuseMismatch = LoggerMessage.Define<string>(LogLevel.Warning, new EventId(1, nameof(LogKeyReuseMismatch)), "Idempotency key reuse with a different request fingerprint. ScopeKey {ScopeKey}");

    private static readonly Action<ILogger, string, Exception?> LogRequestInProgress = LoggerMessage.Define<string>(LogLevel.Information, new EventId(2, nameof(LogRequestInProgress)), "Idempotent request still in progress. ScopeKey {ScopeKey}");

    private static readonly Action<ILogger, string, Exception?> LogResponseReplayed = LoggerMessage.Define<string>(LogLevel.Information, new EventId(3, nameof(LogResponseReplayed)), "Replaying stored idempotent response. ScopeKey {ScopeKey}");

    private static readonly Action<ILogger, string, int, bool, Exception?> LogResponseNotStored = LoggerMessage.Define<string, int, bool>(LogLevel.Information, new EventId(4, nameof(LogResponseNotStored)), "Idempotent response not stored. ScopeKey {ScopeKey} StatusCode {StatusCode} Oversized {Oversized}");

    private static readonly Action<ILogger, string, Exception?> LogClaimLost = LoggerMessage.Define<string>(LogLevel.Warning, new EventId(5, nameof(LogClaimLost)), "Idempotent response was not stored because the claim is no longer owned. ScopeKey {ScopeKey}");

    private static readonly Action<ILogger, string, Exception?> LogCompleteFailed = LoggerMessage.Define<string>(LogLevel.Error, new EventId(6, nameof(LogCompleteFailed)), "Failed to store idempotent response. ScopeKey {ScopeKey}");

    private static readonly Action<ILogger, string, Exception?> LogReleaseFailed = LoggerMessage.Define<string>(LogLevel.Error, new EventId(7, nameof(LogReleaseFailed)), "Failed to release idempotency claim. ScopeKey {ScopeKey}");

    public async Task ExecuteAsync(HttpContext httpContext, Func<Task> next)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(next);

        if (httpContext.User.Identity?.IsAuthenticated != true)
        {
            await WriteProblemAsync(httpContext, StatusCodes.Status401Unauthorized, ProblemDetailsFactory.DetailForStatus(StatusCodes.Status401Unauthorized), null).ConfigureAwait(false);
            return;
        }

        if (!HubUserIdentity.TryGetSubject(httpContext.User, out string subject))
        {
            await WriteProblemAsync(httpContext, StatusCodes.Status403Forbidden, "An authenticated subject claim is required for idempotent requests.", IdempotencyConstants.SubjectRequiredCode).ConfigureAwait(false);
            return;
        }

        var keyValidation = ValidateHeader(httpContext, out string key);
        if (keyValidation == IdempotencyKeyValidation.Missing)
        {
            await WriteProblemAsync(httpContext, StatusCodes.Status400BadRequest, "The Idempotency-Key header is required for this endpoint.", IdempotencyConstants.KeyMissingCode).ConfigureAwait(false);
            return;
        }

        if (keyValidation == IdempotencyKeyValidation.Invalid)
        {
            await WriteProblemAsync(httpContext, StatusCodes.Status400BadRequest, "The Idempotency-Key header value is invalid.", IdempotencyConstants.KeyInvalidCode).ConfigureAwait(false);
            return;
        }

        var cancellationToken = httpContext.RequestAborted;
        byte[] requestBody = await ReadRequestBodyAsync(httpContext, cancellationToken).ConfigureAwait(false);
        string method = httpContext.Request.Method.ToUpperInvariant();
        string queryString = httpContext.Request.QueryString.Value ?? string.Empty;
        string contentType = httpContext.Request.ContentType ?? string.Empty;
        string fingerprint = IdempotencyFingerprint.ComputeRequestFingerprint(method, httpContext.Request.Path.Value ?? string.Empty, queryString, contentType, requestBody);
        string routePattern = (httpContext.GetEndpoint() is RouteEndpoint routeEndpoint ? routeEndpoint.RoutePattern.RawText : httpContext.Request.Path.Value) ?? string.Empty;
        string scopeKey = IdempotencyFingerprint.ComputeScopeKey(subject, method, routePattern, key);

        var now = _timeProvider.GetUtcNow();
        var claimToken = Guid.NewGuid();
        var claim = new IdempotencyRecord
        {
            Id = scopeKey,
            RequestFingerprint = fingerprint,
            Status = IdempotencyRecord.StatusInProgress,
            ClaimToken = claimToken,
            CreatedAtUtc = now,
            LeaseExpiresAtUtc = now + _options.LeaseDuration,
            ExpiresAtUtc = now + _options.Retention
        };

        var outcome = await _store.TryClaimAsync(claim, now, cancellationToken).ConfigureAwait(false);
        switch (outcome.Status)
        {
            case IdempotencyClaimStatus.Mismatch:
                LogKeyReuseMismatch(_logger, scopeKey, null);
                await WriteProblemAsync(httpContext, StatusCodes.Status422UnprocessableEntity, "The Idempotency-Key value was already used with a different request.", IdempotencyConstants.KeyReuseMismatchCode).ConfigureAwait(false);
                return;
            case IdempotencyClaimStatus.InProgress:
                LogRequestInProgress(_logger, scopeKey, null);
                httpContext.Response.Headers.RetryAfter = _options.InProgressRetryAfterSeconds.ToString(CultureInfo.InvariantCulture);
                await WriteProblemAsync(httpContext, StatusCodes.Status409Conflict, "A request with this Idempotency-Key is still in progress.", IdempotencyConstants.RequestInProgressCode).ConfigureAwait(false);
                return;
            case IdempotencyClaimStatus.Completed:
                LogResponseReplayed(_logger, scopeKey, null);
                await WriteStoredResponseAsync(httpContext, outcome.Record!).ConfigureAwait(false);
                return;
            case IdempotencyClaimStatus.Claimed:
                break;
            default:
                throw new InvalidOperationException("Unknown idempotency claim status.");
        }

        await ExecuteClaimedRequestAsync(httpContext, next, scopeKey, claimToken, cancellationToken).ConfigureAwait(false);
    }

    private async Task ExecuteClaimedRequestAsync(HttpContext httpContext, Func<Task> next, string scopeKey, Guid claimToken, CancellationToken cancellationToken)
    {
        var originalBody = httpContext.Response.Body;
        using var capture = new MemoryStream();
        httpContext.Response.Body = capture;
        try
        {
            await next().ConfigureAwait(false);
        }
        catch (Exception)
        {
            httpContext.Response.Body = originalBody;
            await ReleaseBestEffortAsync(scopeKey, claimToken, cancellationToken).ConfigureAwait(false);
            throw;
        }

        httpContext.Response.Body = originalBody;
        int statusCode = httpContext.Response.StatusCode;
        byte[] responseBody = capture.ToArray();
        bool oversized = responseBody.Length > _options.MaxStoredResponseBodyBytes;
        if (statusCode < StatusCodes.Status500InternalServerError && statusCode != StatusCodes.Status429TooManyRequests && !oversized)
        {
            var stored = new StoredIdempotencyResponse(
                statusCode,
                httpContext.Response.ContentType,
                HeaderValue(httpContext.Response.Headers[HeaderNames.Location]),
                HeaderValue(httpContext.Response.Headers[HeaderNames.ETag]),
                responseBody);
            await CompleteBestEffortAsync(scopeKey, claimToken, stored, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            LogResponseNotStored(_logger, scopeKey, statusCode, oversized, null);
            await ReleaseBestEffortAsync(scopeKey, claimToken, cancellationToken).ConfigureAwait(false);
        }

        await originalBody.WriteAsync(responseBody, cancellationToken).ConfigureAwait(false);
        await originalBody.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task CompleteBestEffortAsync(string scopeKey, Guid claimToken, StoredIdempotencyResponse response, CancellationToken cancellationToken)
    {
        try
        {
            var completedAt = _timeProvider.GetUtcNow();
            bool completed = await _store.TryCompleteAsync(scopeKey, claimToken, response, completedAt, completedAt + _options.Retention, cancellationToken).ConfigureAwait(false);
            if (!completed)
            {
                LogClaimLost(_logger, scopeKey, null);
            }
        }
        catch (Exception exception)
        {
            LogCompleteFailed(_logger, scopeKey, exception);
        }
    }

    private async Task ReleaseBestEffortAsync(string scopeKey, Guid claimToken, CancellationToken cancellationToken)
    {
        try
        {
            await _store.TryReleaseAsync(scopeKey, claimToken, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            LogReleaseFailed(_logger, scopeKey, exception);
        }
    }

    private static async Task WriteStoredResponseAsync(HttpContext httpContext, IdempotencyRecord record)
    {
        httpContext.Response.StatusCode = record.ResponseStatusCode!.Value;
        if (!string.IsNullOrEmpty(record.ResponseContentType))
        {
            httpContext.Response.ContentType = record.ResponseContentType;
        }

        if (!string.IsNullOrEmpty(record.ResponseLocation))
        {
            httpContext.Response.Headers[HeaderNames.Location] = record.ResponseLocation;
        }

        if (!string.IsNullOrEmpty(record.ResponseETag))
        {
            httpContext.Response.Headers[HeaderNames.ETag] = record.ResponseETag;
        }

        httpContext.Response.Headers[IdempotencyConstants.ReplayedHeaderName] = IdempotencyConstants.ReplayedHeaderValue;
        byte[] body = Convert.FromBase64String(record.ResponseBodyBase64 ?? string.Empty);
        await httpContext.Response.Body.WriteAsync(body, httpContext.RequestAborted).ConfigureAwait(false);
    }

    private static async Task<byte[]> ReadRequestBodyAsync(HttpContext httpContext, CancellationToken cancellationToken)
    {
        httpContext.Request.EnableBuffering();
        using var buffer = new MemoryStream();
        await httpContext.Request.Body.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
        if (httpContext.Request.Body.CanSeek)
        {
            httpContext.Request.Body.Position = 0;
        }

        return buffer.ToArray();
    }

    private static Task WriteProblemAsync(HttpContext httpContext, int statusCode, string detail, string? code)
    {
        var problem = ProblemDetailsFactory.Create(httpContext, statusCode, detail, code);
        return TypedResults.Problem(problem).ExecuteAsync(httpContext);
    }

    private static IdempotencyKeyValidation ValidateHeader(HttpContext httpContext, out string key)
    {
        key = string.Empty;
        if (!httpContext.Request.Headers.TryGetValue(IdempotencyConstants.HeaderName, out var values) || values.Count == 0)
        {
            return IdempotencyKeyValidation.Missing;
        }

        if (values.Count > 1)
        {
            return IdempotencyKeyValidation.Invalid;
        }

        key = values[0] ?? string.Empty;
        return IdempotencyKeyValidator.Validate(key);
    }

    private static string? HeaderValue(StringValues values) => values.Count == 0 ? null : values.ToString();
}
