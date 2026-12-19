using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace TideBid.Web.Security;

internal static class SecurityHeadersExtensions
{
    private const string ContentTypeOptionsHeader = "X-Content-Type-Options";

    private const string ContentTypeOptionsValue = "nosniff";

    private const string FrameOptionsHeader = "X-Frame-Options";

    private const string FrameOptionsValue = "DENY";

    private const string ReferrerPolicyHeader = "Referrer-Policy";

    private const string ReferrerPolicyValue = "strict-origin-when-cross-origin";

    private const string PermissionsPolicyHeader = "Permissions-Policy";

    private const string PermissionsPolicyValue = "camera=(), microphone=(), geolocation=()";

    private const string ContentSecurityPolicyHeader = "Content-Security-Policy";

    private const string ContentSecurityPolicyValue = "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self' data:; connect-src 'self' ws: wss:; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        return app.Use(async (context, next) =>
        {
            context.Response.Headers[ContentTypeOptionsHeader] = ContentTypeOptionsValue;
            context.Response.Headers[FrameOptionsHeader] = FrameOptionsValue;
            context.Response.Headers[ReferrerPolicyHeader] = ReferrerPolicyValue;
            context.Response.Headers[PermissionsPolicyHeader] = PermissionsPolicyValue;
            context.Response.Headers[ContentSecurityPolicyHeader] = ContentSecurityPolicyValue;
            await next().ConfigureAwait(false);
        });
    }
}
