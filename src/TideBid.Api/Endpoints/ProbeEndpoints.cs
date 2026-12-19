using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace TideBid.Api.Endpoints;

internal static class ProbeEndpoints
{
    public static RouteHandlerBuilder MapSystemProbe(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);
        return group.MapGet("/system/probe", (ClaimsPrincipal user) => TypedResults.Ok(new ProbeResponse(user.FindFirstValue("sub") ?? string.Empty)))
            .WithName("GetSystemProbe")
            .WithSummary("Returns the authenticated subject.")
            .WithDescription("Skeleton probe used to verify authentication and problem handling. It is not a business endpoint.")
            .Produces<ProbeResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .RequireAuthorization();
    }
}
