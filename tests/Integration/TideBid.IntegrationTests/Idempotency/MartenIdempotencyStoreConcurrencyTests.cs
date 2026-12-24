using System.Diagnostics.CodeAnalysis;
using System.Text;
using Marten;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using TideBid.Api.Idempotency;

namespace TideBid.IntegrationTests.Idempotency;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Idempotency")]
[Trait("Requirement", "NFR-06")]
public sealed class MartenIdempotencyStoreConcurrencyTests
{
    private const string ConnectionStringVariable = "ConnectionStrings__tidebid";

    private const int ParallelClaims = 15;

    [Fact]
    public async Task TryClaim_ParallelIdenticalClaims_ExactlyOneClaimedAndNoExceptionEscapes()
    {
        var store = await CreateStoreAsync().ConfigureAwait(true);
        using var documentStore = store.DocumentStore;
        string scopeKey = NewScopeKey();
        var now = TimeProvider.System.GetUtcNow();
        var gate = new StartGate(ParallelClaims);

        var claims = new Task<IdempotencyClaimResult>[ParallelClaims];
        for (int index = 0; index < claims.Length; index++)
        {
            claims[index] = Task.Run(() => ClaimAfterGateAsync(store.Store, scopeKey, gate, now));
        }

        var results = await Task.WhenAll(claims).ConfigureAwait(true);

        results.Count(result => result.Status == IdempotencyClaimStatus.Claimed).ShouldBe(1);
        results.Count(result => result.Status == IdempotencyClaimStatus.InProgress).ShouldBe(ParallelClaims - 1);
    }

    [Fact]
    public async Task TryComplete_ParallelSameToken_NoExceptionEscapesAndRecordCompletes()
    {
        var store = await CreateStoreAsync().ConfigureAwait(true);
        using var documentStore = store.DocumentStore;
        string scopeKey = NewScopeKey();
        var now = TimeProvider.System.GetUtcNow();
        var token = Guid.NewGuid();
        var claim = await store.Store.TryClaimAsync(NewClaim(scopeKey, token, now), now, TestContext.Current.CancellationToken).ConfigureAwait(true);
        claim.Status.ShouldBe(IdempotencyClaimStatus.Claimed);

        var response = new StoredIdempotencyResponse(StatusCodes.Status201Created, "application/json", "/api/v1/landings/test", "\"1\"", Encoding.UTF8.GetBytes("{}"));
        var gate = new StartGate(ParallelClaims);
        var completions = new Task<bool>[ParallelClaims];
        for (int index = 0; index < completions.Length; index++)
        {
            completions[index] = Task.Run(() => CompleteAfterGateAsync(store.Store, scopeKey, token, response, gate, now));
        }

        bool[] results = await Task.WhenAll(completions).ConfigureAwait(true);

        results.Count(completed => completed).ShouldBeGreaterThanOrEqualTo(1);
        var replay = await store.Store.TryClaimAsync(NewClaim(scopeKey, Guid.NewGuid(), now), now, TestContext.Current.CancellationToken).ConfigureAwait(true);
        replay.Status.ShouldBe(IdempotencyClaimStatus.Completed);
    }

    [Fact]
    public async Task TryRelease_ParallelSameToken_NoExceptionEscapesAndRecordIsReleased()
    {
        var store = await CreateStoreAsync().ConfigureAwait(true);
        using var documentStore = store.DocumentStore;
        string scopeKey = NewScopeKey();
        var now = TimeProvider.System.GetUtcNow();
        var token = Guid.NewGuid();
        var claim = await store.Store.TryClaimAsync(NewClaim(scopeKey, token, now), now, TestContext.Current.CancellationToken).ConfigureAwait(true);
        claim.Status.ShouldBe(IdempotencyClaimStatus.Claimed);

        var gate = new StartGate(ParallelClaims);
        var releases = new Task<bool>[ParallelClaims];
        for (int index = 0; index < releases.Length; index++)
        {
            releases[index] = Task.Run(() => ReleaseAfterGateAsync(store.Store, scopeKey, token, gate));
        }

        bool[] results = await Task.WhenAll(releases).ConfigureAwait(true);

        results.Count(released => released).ShouldBeGreaterThanOrEqualTo(1);
        var freshClaim = await store.Store.TryClaimAsync(NewClaim(scopeKey, Guid.NewGuid(), now), now, TestContext.Current.CancellationToken).ConfigureAwait(true);
        freshClaim.Status.ShouldBe(IdempotencyClaimStatus.Claimed);
    }

    private static async Task<(MartenIdempotencyStore Store, DocumentStore DocumentStore)> CreateStoreAsync()
    {
        string? connectionString = Environment.GetEnvironmentVariable(ConnectionStringVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Assert.Skip(
                "Real Marten concurrency tests require a running AppHost and the " + ConnectionStringVariable
                + " environment variable copied from the api resource environment; skipping because it is not set.");
        }

        var documentStore = DocumentStore.For(options =>
        {
            options.Connection(connectionString);
            options.Events.DatabaseSchemaName = "events";
            options.Schema.For<IdempotencyRecord>().DatabaseSchemaName(IdempotencyConstants.SchemaName);
            options.AutoCreateSchemaObjects = JasperFx.AutoCreate.All;
        });
        using var session = documentStore.LightweightSession();
        await session.LoadAsync<IdempotencyRecord>("warmup-" + Guid.NewGuid().ToString("N"), TestContext.Current.CancellationToken).ConfigureAwait(true);
        return (new MartenIdempotencyStore(documentStore, NullLogger<MartenIdempotencyStore>.Instance), documentStore);
    }

    private static string NewScopeKey()
    {
        return IdempotencyFingerprint.ComputeScopeKey(
            "concurrency-test-" + Guid.NewGuid().ToString("N"),
            "POST",
            "/api/v1/landings",
            "key-" + Guid.NewGuid().ToString("N"));
    }

    private static IdempotencyRecord NewClaim(string scopeKey, Guid token, DateTimeOffset now) => new()
    {
        Id = scopeKey,
        RequestFingerprint = "fingerprint-concurrency-test",
        Status = IdempotencyRecord.StatusInProgress,
        ClaimToken = token,
        CreatedAtUtc = now,
        LeaseExpiresAtUtc = now.AddMinutes(2),
        ExpiresAtUtc = now.AddHours(24)
    };

    private static async Task<IdempotencyClaimResult> ClaimAfterGateAsync(
        MartenIdempotencyStore store, string scopeKey, StartGate gate, DateTimeOffset now)
    {
        await gate.ArriveAndWaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        return await store.TryClaimAsync(NewClaim(scopeKey, Guid.NewGuid(), now), now, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    private static async Task<bool> CompleteAfterGateAsync(
        MartenIdempotencyStore store, string scopeKey, Guid token, StoredIdempotencyResponse response, StartGate gate, DateTimeOffset now)
    {
        await gate.ArriveAndWaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        return await store.TryCompleteAsync(scopeKey, token, response, now, now.AddHours(24), TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    private static async Task<bool> ReleaseAfterGateAsync(
        MartenIdempotencyStore store, string scopeKey, Guid token, StartGate gate)
    {
        await gate.ArriveAndWaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        return await store.TryReleaseAsync(scopeKey, token, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    private sealed class StartGate(int participants)
    {
        private readonly TaskCompletionSource _opened = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private int _arrived;

        public Task ArriveAndWaitAsync(CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref _arrived) == participants)
            {
                _opened.TrySetResult();
            }

            return _opened.Task.WaitAsync(cancellationToken);
        }
    }
}
