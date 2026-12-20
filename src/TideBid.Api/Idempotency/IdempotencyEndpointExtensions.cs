using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.OpenApi;

namespace TideBid.Api.Idempotency;

internal static class IdempotencyEndpointExtensions
{
    public static RouteHandlerBuilder RequireIdempotencyKey(this RouteHandlerBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.WithMetadata(new IdempotencyEndpointMetadata());
        builder.Finally(endpointBuilder =>
        {
            var routeBuilder = (RouteEndpointBuilder)endpointBuilder;
            var methods = routeBuilder.Metadata.OfType<IHttpMethodMetadata>().FirstOrDefault()?.HttpMethods;
            if (methods is null || methods.Count != 1 || !string.Equals(methods[0], HttpMethods.Post, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Endpoint '{routeBuilder.RoutePattern.RawText}' requires idempotency but is not a POST endpoint. Idempotency-Key is only supported for POST endpoints.");
            }
        });
        builder.AddOpenApiOperationTransformer((operation, _, _) =>
        {
            operation.Parameters ??= [];
            for (int i = operation.Parameters.Count - 1; i >= 0; i--)
            {
                if (string.Equals(operation.Parameters[i].Name, IdempotencyConstants.HeaderName, StringComparison.OrdinalIgnoreCase))
                {
                    operation.Parameters.RemoveAt(i);
                }
            }

            operation.Parameters.Add(new OpenApiParameter
            {
                Name = IdempotencyConstants.HeaderName,
                In = ParameterLocation.Header,
                Required = true,
                Description = "Client-generated key that makes this POST request safe to retry without repeating its effect.",
                Schema = new OpenApiSchema { Type = JsonSchemaType.String }
            });
            return Task.CompletedTask;
        });
        return builder;
    }
}
