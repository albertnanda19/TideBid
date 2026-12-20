using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace TideBid.Api.Realtime;

[Authorize(Policy = HubSubjectRequirement.PolicyName)]
internal sealed class AuctionHub(UserConnectionTracker connectionTracker, ILogger<AuctionHub> logger) : Hub
{
    private static readonly Action<ILogger, Exception?> _logMissingSubject =
        LoggerMessage.Define(LogLevel.Warning, new EventId(1002, "HubSubjectMissingOnConnect"), "Rejected hub connection because the authenticated principal has no usable subject claim.");

    public override Task OnConnectedAsync()
    {
        if (!HubUserIdentity.TryGetSubject(Context.User, out string subject))
        {
            _logMissingSubject(logger, null);
            Context.Abort();
            return Task.CompletedTask;
        }

        if (!connectionTracker.TryAcquire(subject))
        {
            Context.Abort();
            return Task.CompletedTask;
        }

        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        if (HubUserIdentity.TryGetSubject(Context.User, out string subject))
        {
            connectionTracker.Release(subject);
        }

        return base.OnDisconnectedAsync(exception);
    }
}
