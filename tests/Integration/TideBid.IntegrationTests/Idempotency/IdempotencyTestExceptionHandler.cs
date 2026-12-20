using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using TideBid.Api.Errors;

namespace TideBid.IntegrationTests.Idempotency;

[SuppressMessage("Performance", "CA1812:Internal classes that are apparently never instantiated", Justification = "Instantiated through dependency injection by the exception handler registration in IdempotencyTestHost.")]
internal sealed class IdempotencyTestExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);
        var problem = ProblemDetailsFactory.CreateUnhandled(httpContext);
        await TypedResults.Problem(problem).ExecuteAsync(httpContext).ConfigureAwait(false);
        return true;
    }
}
