namespace TideBid.IntegrationTests.Idempotency;

internal sealed class MutableTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    private readonly object _gate = new();

    private DateTimeOffset _utcNow = utcNow;

    public override DateTimeOffset GetUtcNow()
    {
        lock (_gate)
        {
            return _utcNow;
        }
    }

    public void Advance(TimeSpan amount)
    {
        lock (_gate)
        {
            _utcNow += amount;
        }
    }
}
