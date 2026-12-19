using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TideBid.Api.Errors;

namespace TideBid.Api.Http;

internal static class ApiHttpExtensions
{
    public const string CorsPolicyName = "tidebid-web";

    private const int MaxRequestBodySizeBytes = 1024 * 1024;

    private const int GlobalPermitLimit = 300;

    private const int GlobalWindowSeconds = 60;

    private const int GlobalQueueLimit = 0;

    public static WebApplicationBuilder ConfigureApiRequestLimits(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = MaxRequestBodySizeBytes);
        return builder;
    }

    public static IServiceCollection AddApiJsonOptions(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
        });
        return services;
    }

    public static IServiceCollection AddApiCors(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        string[] allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.AddCors(options => options.AddPolicy(
            CorsPolicyName,
            policy => policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
        return services;
    }

    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = GlobalPermitLimit,
                        Window = TimeSpan.FromSeconds(GlobalWindowSeconds),
                        QueueLimit = GlobalQueueLimit,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                    }));
            options.OnRejected = async (context, _) =>
            {
                var httpContext = context.HttpContext;
                httpContext.Response.Headers.RetryAfter = GlobalWindowSeconds.ToString(CultureInfo.InvariantCulture);
                httpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                var problem = ProblemDetailsFactory.Create(httpContext, StatusCodes.Status429TooManyRequests, ProblemDetailsFactory.DetailForStatus(StatusCodes.Status429TooManyRequests), "RateLimit.Exceeded");
                await TypedResults.Problem(problem).ExecuteAsync(httpContext).ConfigureAwait(false);
            };
        });
        return services;
    }
}
