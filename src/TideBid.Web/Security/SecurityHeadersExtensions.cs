using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace TideBid.Web.Security;

internal static class SecurityHeadersExtensions
{
    internal const string NonceItemKey = "TideBid.Web.CspNonce";

    private const string ContentTypeOptionsHeader = "X-Content-Type-Options";

    private const string ContentTypeOptionsValue = "nosniff";

    private const string FrameOptionsHeader = "X-Frame-Options";

    private const string FrameOptionsValue = "DENY";

    private const string ReferrerPolicyHeader = "Referrer-Policy";

    private const string ReferrerPolicyValue = "strict-origin-when-cross-origin";

    private const string PermissionsPolicyHeader = "Permissions-Policy";

    private const string PermissionsPolicyValue = "camera=(), microphone=(), geolocation=()";

    internal const string ContentSecurityPolicyHeader = "Content-Security-Policy";

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        string authorityOrigin = CreateAuthorityOrigin(
            app.ApplicationServices.GetRequiredService<IOptions<KeycloakOptions>>().Value.Authority);

        return app.Use(async (context, next) =>
        {
            string nonce = CreateNonce();
            context.Items[NonceItemKey] = nonce;
            context.Response.Headers[ContentTypeOptionsHeader] = ContentTypeOptionsValue;
            context.Response.Headers[FrameOptionsHeader] = FrameOptionsValue;
            context.Response.Headers[ReferrerPolicyHeader] = ReferrerPolicyValue;
            context.Response.Headers[PermissionsPolicyHeader] = PermissionsPolicyValue;
            context.Response.Headers[ContentSecurityPolicyHeader] = CreateContentSecurityPolicy(nonce, authorityOrigin);
            await next().ConfigureAwait(false);
        });
    }

    internal static string CreateAuthorityOrigin(string authority)
    {
        ArgumentNullException.ThrowIfNull(authority);

        if (!Uri.TryCreate(authority, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException(
                "Keycloak:Authority must be an absolute http or https URI. Set the Keycloak__Authority environment variable.",
                nameof(authority));
        }

        return $"{uri.Scheme}://{uri.Authority}";
    }

    internal static string CreateNonce()
    {
        return WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
    }

    internal static string CreateContentSecurityPolicy(string nonce, string authorityOrigin)
    {
        ArgumentNullException.ThrowIfNull(nonce);
        ArgumentNullException.ThrowIfNull(authorityOrigin);

        return $"default-src 'self'; script-src 'self' 'wasm-unsafe-eval' 'nonce-{nonce}'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self' data:; connect-src 'self' ws: wss:; frame-ancestors 'none'; base-uri 'self'; form-action 'self' {authorityOrigin}";
    }

    internal static string? GetNonce(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return context.Items.TryGetValue(NonceItemKey, out object? value) ? value as string : null;
    }
}
