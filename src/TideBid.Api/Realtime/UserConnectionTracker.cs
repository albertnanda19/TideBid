using System.Collections.Concurrent;

namespace TideBid.Api.Realtime;

internal sealed class UserConnectionTracker
{
    private readonly ConcurrentDictionary<string, int> _connectionCounts = new(StringComparer.Ordinal);
    private readonly int _maxConnectionsPerUser;

    public UserConnectionTracker(int maxConnectionsPerUser)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxConnectionsPerUser, 1);
        _maxConnectionsPerUser = maxConnectionsPerUser;
    }

    public bool TryAcquire(string userKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userKey);

        int count = _connectionCounts.AddOrUpdate(userKey, 1, static (_, current) => current + 1);
        if (count > _maxConnectionsPerUser)
        {
            Release(userKey);
            return false;
        }

        return true;
    }

    public void Release(string userKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userKey);

        int remaining = _connectionCounts.AddOrUpdate(userKey, 0, static (_, current) => Math.Max(0, current - 1));
        if (remaining == 0)
        {
            _connectionCounts.TryRemove(userKey, out _);
        }
    }
}
