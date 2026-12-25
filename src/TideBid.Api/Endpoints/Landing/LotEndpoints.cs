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
using TideBid.Landing.Contracts.Lots;
using Wolverine;

namespace TideBid.Api.Endpoints.Landing;

internal static class LotEndpoints
{
    private const string IdInvalidCode = "Lot.IdInvalid";

    private const string LandingIdInvalidCode = "Lot.LandingIdInvalid";

    private const string SubjectRequiredCode = "Lot.SubjectRequired";

    public static RouteGroupBuilder MapLots(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);
        group.MapPost("/landings/{landingId}/lots", CreateLotAsync)
            .WithName("CreateLot")
            .WithSummary("Creates and grades a fish lot for a landing.")
            .WithDescription("Creates and grades a sale lot for the landing with the given id. Requires the officer role and an Idempotency-Key header. The creator identity is taken from the authenticated subject claim, never from the request body. The first lot for a landing seals the landing atomically in the same commit. Idempotency semantics are unchanged: a stored 409 Lot.VersionConflict response is replayed unchanged to retries with the same key and body, so after a version conflict a new attempt must use a new Idempotency-Key.")
            .Produces<LotRepresentation>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413RequestEntityTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireAuthorization(ApiRoles.Officer)
            .RequireIdempotencyKey();
        group.MapGet("/lots", ListLotsAsync)
            .WithName("ListLots")
            .WithSummary("Lists fish lots for auction session composition.")
            .WithDescription("Returns one page of fish lots with status, vessel name, catch zone and landed-at time. Query parameters: page (starts at 1, default 1), pageSize (default 20, maximum 100), sort (createdAtUtc for ascending or -createdAtUtc for descending, default -createdAtUtc) and an optional status filter (Available or Scheduled). Invalid values return 400 with a stable Lot.* code. Requires the auctioneer or admin role.")
            .Produces<LotListRepresentation>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireAuthorization(ApiRoles.AuctioneerOrAdmin);
        group.MapGet("/lots/{lotId}", GetLotAsync)
            .WithName("GetLot")
            .WithSummary("Returns a fish lot.")
            .WithDescription("Returns the fish lot with the given id together with its stream version as a strong ETag header. Requires the officer, auctioneer or admin role.")
            .Produces<LotRepresentation>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(ApiRoles.OfficerAuctioneerOrAdmin);
        group.MapGet("/lots/{lotId}/label", GetLotLabelAsync)
            .WithName("GetLotLabel")
            .WithSummary("Downloads the PDF label for a fish lot.")
            .WithDescription("Returns the printable PDF label for the lot with the given id as an application/pdf file download. Requires the officer or admin role. No idempotency key is required.")
            .Produces<byte[]>(StatusCodes.Status200OK, "application/pdf")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status500InternalServerError)
            .RequireAuthorization(ApiRoles.OfficerOrAdmin);
        return group;
    }

    private static async Task<IResult> CreateLotAsync(
        string landingId,
        LotRequest? request,
        HttpContext httpContext,
        [FromServices] IMessageBus bus,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(landingId);
        request ??= new LotRequest(null, null, 0, 0);
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(bus);
        if (!Guid.TryParse(landingId, out var id))
        {
            return Problem(httpContext, StatusCodes.Status400BadRequest, "Landing id must be a valid Guid.", LandingIdInvalidCode);
        }

        if (!HubUserIdentity.TryGetSubject(httpContext.User, out string subject))
        {
            return Problem(httpContext, StatusCodes.Status403Forbidden, "An authenticated subject claim is required to create a lot.", SubjectRequiredCode);
        }

        var command = new CreateLotCommand(id, request.SpeciesCode, request.Grade, request.WeightKg, request.ReservePricePerKg, subject);
        var result = await bus.InvokeAsync<Result<LotResponse>>(command, cancellationToken).ConfigureAwait(false);
        return result.ToProblemResult(httpContext, lot =>
        {
            httpContext.Response.Headers.ETag = LandingETag.Format(lot.Version);
            return TypedResults.Created($"/api/v1/lots/{lot.LotId}", LotRepresentation.FromLot(lot));
        });
    }

    private static async Task<IResult> ListLotsAsync(
        int? page,
        int? pageSize,
        string? sort,
        string? status,
        HttpContext httpContext,
        [FromServices] IMessageBus bus,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(bus);
        var query = new GetLotsQuery(page ?? 1, pageSize ?? 20, sort, status);
        var result = await bus.InvokeAsync<Result<LotListResponse>>(query, cancellationToken).ConfigureAwait(false);
        return result.ToProblemResult(httpContext, list => TypedResults.Ok(LotListRepresentation.FromList(list)));
    }

    private static async Task<IResult> GetLotAsync(string lotId, HttpContext httpContext, [FromServices] IMessageBus bus, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lotId);
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(bus);
        if (!Guid.TryParse(lotId, out var id))
        {
            return Problem(httpContext, StatusCodes.Status400BadRequest, "Lot id must be a valid Guid.", IdInvalidCode);
        }

        var result = await bus.InvokeAsync<Result<LotResponse>>(new GetLotQuery(id), cancellationToken).ConfigureAwait(false);
        return result.ToProblemResult(httpContext, lot =>
        {
            httpContext.Response.Headers.ETag = LandingETag.Format(lot.Version);
            return TypedResults.Ok(LotRepresentation.FromLot(lot));
        });
    }

    private static async Task<IResult> GetLotLabelAsync(string lotId, HttpContext httpContext, [FromServices] IMessageBus bus, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lotId);
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(bus);
        if (!Guid.TryParse(lotId, out var id))
        {
            return Problem(httpContext, StatusCodes.Status400BadRequest, "Lot id must be a valid Guid.", IdInvalidCode);
        }

        var result = await bus.InvokeAsync<Result<LotLabelResponse>>(new GetLotLabelQuery(id), cancellationToken).ConfigureAwait(false);
        return result.ToProblemResult(httpContext, label => TypedResults.File(label.Content, label.ContentType, label.FileName));
    }

    private static ProblemHttpResult Problem(HttpContext httpContext, int statusCode, string detail, string code) =>
        TypedResults.Problem(ProblemDetailsFactory.Create(httpContext, statusCode, detail, code));
}
