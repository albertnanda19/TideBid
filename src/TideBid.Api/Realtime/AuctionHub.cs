using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace TideBid.Api.Realtime;

[Authorize]
internal sealed class AuctionHub(UserConnectionTracker connectionTracker) : Hub
{
    public override Task OnConnectedAsync()
    {
        if (!connectionTracker.TryAcquire(UserKey()))
        {
            Context.Abort();
            return Task.CompletedTask;
        }

        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        connectionTracker.Release(UserKey());
        return base.OnDisconnectedAsync(exception);
    }

    private string UserKey() =>
        Context.User?.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? Context.User?.FindFirstValue("sub")
        ?? Context.ConnectionId;
}
