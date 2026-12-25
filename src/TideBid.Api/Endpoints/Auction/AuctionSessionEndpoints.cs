using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using TideBid.Api.Errors;
using TideBid.Api.Idempotency;
using TideBid.Api.Realtime;
using TideBid.Api.Security;
using TideBid.Auction.Contracts.Sessions;
using TideBid.BuildingBlocks.Results;
using Wolverine;

namespace TideBid.Api.Endpoints.Auction;

[SuppressMessage("Review", "CA1031:Do not catch general exception types", Justification = "A transactional conflict escaping the handler is translated to the stable Auction conflict code instead of the generic messaging code.")]
internal static class AuctionSessionEndpoints
{
    private const string IdInvalidCode = "AuctionSession.IdInvalid";

    private const string SubjectRequiredCode = "AuctionSession.SubjectRequired";

    private const string LotAlreadyInActiveSessionCode = "AuctionSession.LotAlreadyInActiveSession";

    private const string AlreadyCancelledCode = "AuctionSession.AlreadyCancelled";

    public static RouteGroupBuilder MapAuctionSessions(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);
        group.MapPost("/auction-sessions", ComposeAuctionSessionAsync)
            .WithName("ComposeAuctionSession")
            .WithSummary("Composes an auction session from lots.")
            .WithDescription("Composes a new auction session from the given lots. Requires the auctioneer role and an Idempotency-Key header. The composer identity is taken from the authenticated subject claim, never from the request body. The reserve price of every lot is taken server-side from the Landing module and snapshotted into the session; a client can never supply it. If any lot is not found the whole composition fails with 404. A lot that is already scheduled in an active session fails the whole composition with 409. A stored 409 response is replayed unchanged to retries with the same key and body, so after a conflict a new attempt must use a new Idempotency-Key.")
            .Produces<AuctionSessionRepresentation>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413RequestEntityTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireAuthorization(ApiRoles.Auctioneer)
            .RequireIdempotencyKey();
        group.MapGet("/auction-sessions/{sessionId}", GetAuctionSessionAsync)
            .WithName("GetAuctionSession")
            .WithSummary("Returns an auction session.")
            .WithDescription("Returns the auction session with the given id together with its ETag header. Requires the auctioneer or admin role.")
            .Produces<AuctionSessionRepresentation>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(ApiRoles.AuctioneerOrAdmin);
        group.MapPost("/auction-sessions/{sessionId}/cancel", CancelAuctionSessionAsync)
            .WithName("CancelAuctionSession")
            .WithSummary("Cancels an auction session.")
            .WithDescription("Cancels the auction session with the given id and releases all of its lots. Requires the auctioneer role and an Idempotency-Key header. The canceller identity is taken from the authenticated subject claim, never from the request body. Cancelling an already cancelled session fails with 409.")
            .Produces<AuctionSessionRepresentation>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413RequestEntityTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireAuthorization(ApiRoles.Auctioneer)
            .RequireIdempotencyKey();
        return group;
    }

    private static async Task<IResult> ComposeAuctionSessionAsync(
        AuctionSessionRequest? request,
        HttpContext httpContext,
        [FromServices] IMessageBus bus,
        CancellationToken cancellationToken)
    {
        request ??= new AuctionSessionRequest(null, 0);
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(bus);
        if (!HubUserIdentity.TryGetSubject(httpContext.User, out string subject))
        {
            return Problem(httpContext, StatusCodes.Status403Forbidden, "An authenticated subject claim is required to compose an auction session.", SubjectRequiredCode);
        }

        var lots = request.Lots ?? [];
        var command = new ComposeAuctionSessionCommand(lots, request.TickIntervalMilliseconds, subject);
        Result<AuctionSessionResponse> result;
        try
        {
            result = await bus.InvokeAsync<Result<AuctionSessionResponse>>(command, cancellationToken).ConfigureAwait(false);
        } catch (Exception exception) when (TransactionalConflictErrorMapper.TryMap(exception, out _))
        {
            return Problem(httpContext, StatusCodes.Status409Conflict, "A lot is already scheduled in an active auction session.", LotAlreadyInActiveSessionCode);
        }

        return result.ToProblemResult(httpContext, session =>
        {
            httpContext.Response.Headers.ETag = AuctionSessionETag.Format(session);
            return TypedResults.Created($"/api/v1/auction-sessions/{session.AuctionSessionId}", AuctionSessionRepresentation.FromResponse(session));
        });
    }

    private static async Task<IResult> GetAuctionSessionAsync(string sessionId, HttpContext httpContext, [FromServices] IMessageBus bus, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sessionId);
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(bus);
        if (!Guid.TryParse(sessionId, out var id))
        {
            return Problem(httpContext, StatusCodes.Status400BadRequest, "Auction session id must be a valid Guid.", IdInvalidCode);
        }

        var result = await bus.InvokeAsync<Result<AuctionSessionResponse>>(new GetAuctionSessionQuery(id), cancellationToken).ConfigureAwait(false);
        return result.ToProblemResult(httpContext, session =>
        {
            httpContext.Response.Headers.ETag = AuctionSessionETag.Format(session);
            return TypedResults.Ok(AuctionSessionRepresentation.FromResponse(session));
        });
    }

    private static async Task<IResult> CancelAuctionSessionAsync(
        string sessionId,
        HttpContext httpContext,
        [FromServices] IMessageBus bus,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sessionId);
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(bus);
        if (!Guid.TryParse(sessionId, out var id))
        {
            return Problem(httpContext, StatusCodes.Status400BadRequest, "Auction session id must be a valid Guid.", IdInvalidCode);
        }

        if (!HubUserIdentity.TryGetSubject(httpContext.User, out string subject))
        {
            return Problem(httpContext, StatusCodes.Status403Forbidden, "An authenticated subject claim is required to cancel an auction session.", SubjectRequiredCode);
        }

        var command = new CancelAuctionSessionCommand(id, subject);
        Result<AuctionSessionResponse> result;
        try
        {
            result = await bus.InvokeAsync<Result<AuctionSessionResponse>>(command, cancellationToken).ConfigureAwait(false);
        } catch (Exception exception) when (TransactionalConflictErrorMapper.TryMap(exception, out _))
        {
            return Problem(httpContext, StatusCodes.Status409Conflict, "The auction session has already been cancelled.", AlreadyCancelledCode);
        }

        return result.ToProblemResult(httpContext, session =>
        {
            httpContext.Response.Headers.ETag = AuctionSessionETag.Format(session);
            return TypedResults.Ok(AuctionSessionRepresentation.FromResponse(session));
        });
    }

    private static ProblemHttpResult Problem(HttpContext httpContext, int statusCode, string detail, string code) =>
        TypedResults.Problem(ProblemDetailsFactory.Create(httpContext, statusCode, detail, code));
}
