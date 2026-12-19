using Microsoft.AspNetCore.Http;
using TideBid.BuildingBlocks.Results;

namespace TideBid.Api.Errors;

internal static class ResultProblemExtensions
{
    public static IResult ToProblemResult(this Result result, HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(httpContext);
        if (result.IsSuccess)
        {
            throw new InvalidOperationException("Cannot convert a successful result to a problem result.");
        }

        return TypedResults.Problem(ProblemDetailsFactory.CreateFromErrors(httpContext, result.Errors));
    }

    public static IResult ToProblemResult<TValue>(this Result<TValue> result, HttpContext httpContext, Func<TValue, IResult> onSuccess)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(onSuccess);
        return result.IsSuccess
            ? onSuccess(result.Value)
            : TypedResults.Problem(ProblemDetailsFactory.CreateFromErrors(httpContext, result.Errors));
    }
}
