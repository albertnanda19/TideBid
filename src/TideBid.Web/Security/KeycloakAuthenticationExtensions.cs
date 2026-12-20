using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace TideBid.Web.Security;

internal static class KeycloakAuthenticationExtensions
{
    private const string AuthCookieName = ".TideBid.Auth";

    private static readonly TimeSpan _authCookieLifetime = TimeSpan.FromHours(8);

    public static IServiceCollection AddKeycloakAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddSingleton<IValidateOptions<KeycloakOptions>, KeycloakOptionsValidator>();
        services.AddOptions<KeycloakOptions>()
            .BindConfiguration(KeycloakOptions.SectionName)
            .ValidateOnStart();

        var keycloakOptions = configuration.GetSection(KeycloakOptions.SectionName).Get<KeycloakOptions>() ?? new KeycloakOptions();

        services.AddTransient<IClaimsTransformation, KeycloakRolesClaimsTransformation>();
        services.AddScoped<AuthenticationStateProvider, PersistedAuthenticationStateWriter>();

        services.AddAuthentication(options =>
        {
            options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
        })
        .AddCookie(options =>
        {
            options.Cookie.Name = AuthCookieName;
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.ExpireTimeSpan = _authCookieLifetime;
            options.SlidingExpiration = true;
        })
        .AddOpenIdConnect(options =>
        {
            options.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            options.Authority = keycloakOptions.Authority;
            options.ClientId = keycloakOptions.ClientId;
            options.RequireHttpsMetadata = keycloakOptions.RequireHttpsMetadata;
            options.ResponseType = "code";
            options.UsePkce = true;
            options.SaveTokens = true;
            options.GetClaimsFromUserInfoEndpoint = true;
            options.MapInboundClaims = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                NameClaimType = "name",
                RoleClaimType = ClaimTypes.Role
            };
            options.Scope.Add("openid");
            options.Scope.Add("profile");
        });

        services.AddAuthorizationBuilder()
            .AddPolicy(WebRoles.Fisher, policy => policy.RequireRole(WebRoles.Fisher))
            .AddPolicy(WebRoles.Officer, policy => policy.RequireRole(WebRoles.Officer))
            .AddPolicy(WebRoles.Auctioneer, policy => policy.RequireRole(WebRoles.Auctioneer))
            .AddPolicy(WebRoles.Buyer, policy => policy.RequireRole(WebRoles.Buyer))
            .AddPolicy(WebRoles.Admin, policy => policy.RequireRole(WebRoles.Admin));

        return services;
    }
}
