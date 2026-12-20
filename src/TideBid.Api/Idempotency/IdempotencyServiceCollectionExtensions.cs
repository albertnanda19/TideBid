using Marten;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace TideBid.Api.Idempotency;

internal static class IdempotencyServiceCollectionExtensions
{
    public static IServiceCollection AddApiIdempotency(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<IdempotencyOptions>()
            .BindConfiguration(IdempotencyOptions.SectionName)
            .Validate(options => options.Retention > TimeSpan.Zero, "Idempotency:Retention must be greater than zero.")
            .Validate(options => options.LeaseDuration > TimeSpan.Zero, "Idempotency:LeaseDuration must be greater than zero.")
            .Validate(options => options.LeaseDuration < options.Retention, "Idempotency:LeaseDuration must be shorter than Idempotency:Retention.")
            .Validate(options => options.MaxStoredResponseBodyBytes > 0, "Idempotency:MaxStoredResponseBodyBytes must be greater than zero.")
            .Validate(options => options.InProgressRetryAfterSeconds >= 1, "Idempotency:InProgressRetryAfterSeconds must be at least 1.")
            .ValidateOnStart();

        services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        services.ConfigureMarten(options => options.Schema.For<IdempotencyRecord>().DatabaseSchemaName(IdempotencyConstants.SchemaName));
        services.TryAddSingleton<IIdempotencyStore, MartenIdempotencyStore>();
        services.TryAddSingleton<IdempotencyExecutor>();
        return services;
    }

    public static IApplicationBuilder UseApiIdempotency(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var executor = app.ApplicationServices.GetRequiredService<IdempotencyExecutor>();
        app.Use(async (httpContext, next) =>
        {
            if (httpContext.GetEndpoint()?.Metadata.GetMetadata<IdempotencyEndpointMetadata>() is null)
            {
                await next().ConfigureAwait(false);
                return;
            }

            await executor.ExecuteAsync(httpContext, next).ConfigureAwait(false);
        });
        return app;
    }
}
