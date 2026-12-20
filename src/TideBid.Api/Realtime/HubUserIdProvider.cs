using Microsoft.AspNetCore.SignalR;

namespace TideBid.Api.Realtime;

internal sealed class HubUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        return HubUserIdentity.TryGetSubject(connection.User, out string subject) ? subject : null;
    }
}
