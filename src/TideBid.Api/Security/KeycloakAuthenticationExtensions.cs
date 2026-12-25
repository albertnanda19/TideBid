using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace TideBid.Api.Security;

internal static class KeycloakAuthenticationExtensions
{
    public static IServiceCollection AddKeycloakAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<KeycloakOptions>()
            .BindConfiguration(KeycloakOptions.SectionName)
            .Validate(options => Uri.TryCreate(options.Authority, UriKind.Absolute, out _), "Keycloak Authority must be an absolute URI.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.Audience), "Keycloak Audience is required.")
            .ValidateOnStart();

        var keycloakOptions = configuration.GetSection(KeycloakOptions.SectionName).Get<KeycloakOptions>() ?? new KeycloakOptions();

        services.AddTransient<IClaimsTransformation, KeycloakRolesClaimsTransformation>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = keycloakOptions.Authority;
                options.Audience = keycloakOptions.Audience;
                options.RequireHttpsMetadata = keycloakOptions.RequireHttpsMetadata;
                options.MapInboundClaims = false;
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        string? accessToken = context.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(accessToken) && context.HttpContext.Request.Path.StartsWithSegments("/hubs", StringComparison.Ordinal))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    }
                };
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    ValidAudience = keycloakOptions.Audience
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(ApiRoles.Fisher, policy => policy.RequireRole(ApiRoles.Fisher))
            .AddPolicy(ApiRoles.Officer, policy => policy.RequireRole(ApiRoles.Officer))
            .AddPolicy(ApiRoles.Auctioneer, policy => policy.RequireRole(ApiRoles.Auctioneer))
            .AddPolicy(ApiRoles.Buyer, policy => policy.RequireRole(ApiRoles.Buyer))
            .AddPolicy(ApiRoles.Admin, policy => policy.RequireRole(ApiRoles.Admin))
            .AddPolicy(ApiRoles.OfficerOrAdmin, policy => policy.RequireRole(ApiRoles.Officer, ApiRoles.Admin))
            .AddPolicy(ApiRoles.AuctioneerOrAdmin, policy => policy.RequireRole(ApiRoles.Auctioneer, ApiRoles.Admin))
            .AddPolicy(ApiRoles.OfficerAuctioneerOrAdmin, policy => policy.RequireRole(ApiRoles.Officer, ApiRoles.Auctioneer, ApiRoles.Admin));

        return services;
    }
}
