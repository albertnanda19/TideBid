using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TideBid.Api.Persistence;

namespace TideBid.Api.Caching;

internal static class HybridCacheExtensions
{
    public static IServiceCollection AddApiCaching(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        string connectionString = InfrastructureConnectionNames.GetRequired(configuration, InfrastructureConnectionNames.Valkey);

        services.AddOptions<CacheOptions>()
            .BindConfiguration(CacheOptions.SectionName)
            .Validate(options => options.MaximumPayloadBytes is >= 1024 and <= 10 * 1024 * 1024, "Caching:MaximumPayloadBytes must be between 1024 and 10485760.")
            .Validate(options => options.MaximumKeyLength is >= 64 and <= 1024, "Caching:MaximumKeyLength must be between 64 and 1024.")
            .Validate(options => options.DefaultExpirationSeconds > 0, "Caching:DefaultExpirationSeconds must be positive.")
            .Validate(options => options.LocalCacheExpirationSeconds > 0, "Caching:LocalCacheExpirationSeconds must be positive.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.InstanceName), "Caching:InstanceName is required.")
            .ValidateOnStart();

        var cacheOptions = configuration.GetSection(CacheOptions.SectionName).Get<CacheOptions>() ?? new CacheOptions();

        services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = connectionString;
            options.InstanceName = cacheOptions.InstanceName;
        });

        services.AddHybridCache(options =>
        {
            options.MaximumPayloadBytes = cacheOptions.MaximumPayloadBytes;
            options.MaximumKeyLength = cacheOptions.MaximumKeyLength;
            options.DefaultEntryOptions = new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromSeconds(cacheOptions.DefaultExpirationSeconds),
                LocalCacheExpiration = TimeSpan.FromSeconds(cacheOptions.LocalCacheExpirationSeconds)
            };
        });

        return services;
    }
}
