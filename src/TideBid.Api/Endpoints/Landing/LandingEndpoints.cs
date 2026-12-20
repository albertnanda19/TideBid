using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using TideBid.Api.Errors;
using TideBid.Api.Idempotency;
using TideBid.Api.Realtime;
using TideBid.Api.Security;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Contracts.Landings;
using Wolverine;

namespace TideBid.Api.Endpoints.Landing;

internal static class LandingEndpoints
{
    private const string IdInvalidCode = "Landing.IdInvalid";

    private const string IfMatchRequiredCode = "Landing.IfMatchRequired";

    private const string IfMatchInvalidCode = "Landing.IfMatchInvalid";

    private const string SubjectRequiredCode = "Landing.SubjectRequired";

    private const int PreconditionRequiredStatusCode = 428;

    public static RouteGroupBuilder MapLandings(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);
        group.MapPost("/landings", CreateLandingAsync)
            .WithName("CreateLanding")
            .WithSummary("Records a vessel landing.")
            .WithDescription("Records a vessel landing declared by a fish auction officer. Requires the officer role and an Idempotency-Key header. The recorder identity is taken from the authenticated subject claim, never from the request body.")
            .Produces<LandingRepresentation>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequireAuthorization(ApiRoles.Officer)
            .RequireIdempotencyKey();
        group.MapGet("/landings/{landingId}", GetLandingAsync)
            .WithName("GetLanding")
            .WithSummary("Returns a vessel landing.")
            .WithDescription("Returns the vessel landing with the given id together with its stream version as a strong ETag header. Requires the officer or admin role.")
            .Produces<LandingRepresentation>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(ApiRoles.OfficerOrAdmin);
        group.MapPut("/landings/{landingId}", CorrectLandingAsync)
            .WithName("CorrectLanding")
            .WithSummary("Corrects a vessel landing.")
            .WithDescription("Replaces the five declared fields of an unsealed vessel landing. Requires the officer role and an If-Match header holding the expected stream version as a strong quoted ETag. The corrector identity is taken from the authenticated subject claim, never from the request body.")
            .Produces<LandingRepresentation>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(PreconditionRequiredStatusCode)
            .RequireAuthorization(ApiRoles.Officer);
        return group;
    }

    private static async Task<IResult> CreateLandingAsync(
        LandingRequest? request,
        HttpContext httpContext,
        [FromServices] IMessageBus bus,
        CancellationToken cancellationToken)
    {
        request ??= new LandingRequest(null, null, null, null, null);
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(bus);
        if (!HubUserIdentity.TryGetSubject(httpContext.User, out string subject))
        {
            return Problem(httpContext, StatusCodes.Status403Forbidden, "An authenticated subject claim is required to record a landing.", SubjectRequiredCode);
        }

        var command = new RecordLandingCommand(request.VesselName, request.VesselRegistrationNumber, request.SkipperName, request.CatchZoneCode, request.LandedAt, subject);
        var result = await bus.InvokeAsync<Result<LandingResponse>>(command, cancellationToken).ConfigureAwait(false);
        return result.ToProblemResult(httpContext, landing =>
        {
            httpContext.Response.Headers.ETag = LandingETag.Format(landing.Version);
            return TypedResults.Created($"/api/v1/landings/{landing.LandingId}", LandingRepresentation.FromLanding(landing));
        });
    }

    private static async Task<IResult> GetLandingAsync(string landingId, HttpContext httpContext, [FromServices] IMessageBus bus, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(landingId);
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(bus);
        if (!Guid.TryParse(landingId, out var id))
        {
            return Problem(httpContext, StatusCodes.Status400BadRequest, "Landing id must be a valid Guid.", IdInvalidCode);
        }

        var result = await bus.InvokeAsync<Result<LandingResponse>>(new GetLandingQuery(id), cancellationToken).ConfigureAwait(false);
        return result.ToProblemResult(httpContext, landing =>
        {
            httpContext.Response.Headers.ETag = LandingETag.Format(landing.Version);
            return TypedResults.Ok(LandingRepresentation.FromLanding(landing));
        });
    }

    private static async Task<IResult> CorrectLandingAsync(
        string landingId,
        LandingRequest? request,
        [FromHeader(Name = LandingETag.IfMatchHeaderName)] string? ifMatch,
        HttpContext httpContext,
        [FromServices] IMessageBus bus,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(landingId);
        request ??= new LandingRequest(null, null, null, null, null);
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(bus);
        if (!Guid.TryParse(landingId, out var id))
        {
            return Problem(httpContext, StatusCodes.Status400BadRequest, "Landing id must be a valid Guid.", IdInvalidCode);
        }

        if (string.IsNullOrEmpty(ifMatch))
        {
            return Problem(httpContext, PreconditionRequiredStatusCode, "The If-Match header is required to correct a landing.", IfMatchRequiredCode);
        }

        if (!LandingETag.TryParse(ifMatch, out long expectedVersion))
        {
            return Problem(httpContext, StatusCodes.Status400BadRequest, "The If-Match header must be a strong ETag holding a non-negative integer version.", IfMatchInvalidCode);
        }

        if (!HubUserIdentity.TryGetSubject(httpContext.User, out string subject))
        {
            return Problem(httpContext, StatusCodes.Status403Forbidden, "An authenticated subject claim is required to correct a landing.", SubjectRequiredCode);
        }

        var command = new CorrectLandingCommand(id, request.VesselName, request.VesselRegistrationNumber, request.SkipperName, request.CatchZoneCode, request.LandedAt, subject, expectedVersion);
        var result = await bus.InvokeAsync<Result<LandingResponse>>(command, cancellationToken).ConfigureAwait(false);
        return result.ToProblemResult(httpContext, landing =>
        {
            httpContext.Response.Headers.ETag = LandingETag.Format(landing.Version);
            return TypedResults.Ok(LandingRepresentation.FromLanding(landing));
        });
    }

    private static ProblemHttpResult Problem(HttpContext httpContext, int statusCode, string detail, string code) =>
        TypedResults.Problem(ProblemDetailsFactory.Create(httpContext, statusCode, detail, code));
}
