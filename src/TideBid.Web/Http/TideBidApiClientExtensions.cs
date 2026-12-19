using Microsoft.Extensions.DependencyInjection;

namespace TideBid.Web.Http;

internal static class TideBidApiClientExtensions
{
    private const string ApiServiceName = "api";

    private static readonly Uri _apiBaseAddress = new($"http://{ApiServiceName}/", UriKind.Absolute);

    public static IServiceCollection AddTideBidApiClient(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHttpContextAccessor();
        services.AddTransient<AccessTokenHandler>();
        services.AddHttpClient<TideBidApiClient>(client => client.BaseAddress = _apiBaseAddress)
            .AddHttpMessageHandler<AccessTokenHandler>();

        return services;
    }
}
