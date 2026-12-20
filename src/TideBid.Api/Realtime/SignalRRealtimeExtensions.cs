using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TideBid.Api.Persistence;

namespace TideBid.Api.Realtime;

internal static class SignalRRealtimeExtensions
{
    public const string AuctionHubPath = "/hubs/auction";

    public static IServiceCollection AddApiRealtime(this IServiceCollection services, IConfiguration configuration, bool infrastructureEnabled)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<AuctionSignalROptions>()
            .BindConfiguration(AuctionSignalROptions.SectionName)
            .Validate(options => options.MaxConnectionsPerUser is >= 1 and <= 100, "SignalR:MaxConnectionsPerUser must be between 1 and 100.")
            .ValidateOnStart();

        services.AddSingleton(sp => new UserConnectionTracker(sp.GetRequiredService<IOptions<AuctionSignalROptions>>().Value.MaxConnectionsPerUser));

        var signalR = services.AddSignalR();
        services.AddSingleton<IUserIdProvider, HubUserIdProvider>();
        services.AddSingleton<IAuthorizationHandler, HubSubjectAuthorizationHandler>();
        services.AddAuthorizationBuilder()
            .AddPolicy(HubSubjectRequirement.PolicyName, policy =>
            {
                policy.RequireAuthenticatedUser();
                policy.Requirements.Add(new HubSubjectRequirement());
            });
        if (infrastructureEnabled)
        {
            string connectionString = InfrastructureConnectionNames.GetRequired(configuration, InfrastructureConnectionNames.Valkey);
            signalR.AddStackExchangeRedis(connectionString);
        }

        return services;
    }

    public static WebApplication MapAuctionHub(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.MapHub<AuctionHub>(AuctionHubPath);
        return app;
    }
}
