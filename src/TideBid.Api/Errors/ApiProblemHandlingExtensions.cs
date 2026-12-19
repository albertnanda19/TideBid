using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace TideBid.Api.Errors;

internal static class ApiProblemHandlingExtensions
{
    public static IServiceCollection AddApiProblemHandling(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        return services;
    }

    public static WebApplication UseApiProblemHandling(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseExceptionHandler();
        app.UseStatusCodePages(async context =>
        {
            var httpContext = context.HttpContext;
            if (httpContext.Response.HasStarted)
            {
                return;
            }

            int statusCode = httpContext.Response.StatusCode;
            string detail = ProblemDetailsFactory.DetailForStatus(statusCode);
            await TypedResults.Problem(ProblemDetailsFactory.Create(httpContext, statusCode, detail)).ExecuteAsync(httpContext).ConfigureAwait(false);
        });
        return app;
    }
}
