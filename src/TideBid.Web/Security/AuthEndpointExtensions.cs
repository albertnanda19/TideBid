using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace TideBid.Web.Security;

internal static class AuthEndpointExtensions
{
    private const string LoginPath = "/auth/login";

    private const string LogoutPath = "/auth/logout";

    private const string HomePath = "/";

    public static IEndpointRouteBuilder MapKeycloakAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.MapGet(LoginPath, () => Results.Challenge(new AuthenticationProperties { RedirectUri = HomePath }));

        endpoints.MapPost(LogoutPath, async (IAntiforgery antiforgery, HttpContext context) =>
        {
            await antiforgery.ValidateRequestAsync(context).ConfigureAwait(false);
            return Results.SignOut(
                new AuthenticationProperties { RedirectUri = HomePath },
                [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme]);
        });

        return endpoints;
    }
}
