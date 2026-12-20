namespace TideBid.IntegrationTests.Idempotency;

internal enum IdempotencyTestMode
{
    Normal,
    ServerError,
    ValidationProblem,
    Throwing,
    Gated
}

internal sealed record TestItemResponse(string Id, string Name);

internal sealed class IdempotencyTestEndpointState
{
    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly TaskCompletionSource _releaseGate = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private int _executionCount;

    public IdempotencyTestMode Mode { get; set; }

    public int ExecutionCount => Volatile.Read(ref _executionCount);

    public Task Started => _started.Task;

    public Task ReleaseGate => _releaseGate.Task;

    public int RecordExecution() => Interlocked.Increment(ref _executionCount);

    public void SignalStarted() => _started.TrySetResult();

    public void OpenReleaseGate() => _releaseGate.TrySetResult();
}
