using Asp.Versioning;
using Asp.Versioning.ApiExplorer;
using Asp.Versioning.OpenApi;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Scalar.AspNetCore;

namespace TideBid.Api.Versioning;

internal static class ApiVersioningExtensions
{
    public static IServiceCollection AddVersionedApi(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1, 0);
                options.AssumeDefaultVersionWhenUnspecified = true;
                options.ReportApiVersions = true;
            })
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'VVV";
                options.SubstituteApiVersionInUrl = true;
            })
            .AddOpenApi();
        return services;
    }

    public static WebApplication MapVersionedDocumentation(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (!app.Environment.IsDevelopment())
        {
            return app;
        }

        app.MapOpenApi().WithDocumentPerVersion();
        app.MapScalarApiReference(options =>
        {
            var descriptions = app.DescribeApiVersions();
            for (int i = 0; i < descriptions.Count; i++)
            {
                var description = descriptions[i];
                options.AddDocument(description.GroupName, description.GroupName, isDefault: i == descriptions.Count - 1);
            }
        });
        return app;
    }
}
