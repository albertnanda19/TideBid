using TideBid.Api.Idempotency;

namespace TideBid.IntegrationTests.Idempotency;

internal sealed class InMemoryIdempotencyStore : IIdempotencyStore
{
    private readonly object _gate = new();

    private readonly Dictionary<string, IdempotencyRecord> _records = [];

    public int RecordCount
    {
        get
        {
            lock (_gate)
            {
                return _records.Count;
            }
        }
    }

    public Task<IdempotencyClaimResult> TryClaimAsync(IdempotencyRecord claim, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(claim);
        lock (_gate)
        {
            _records.TryGetValue(claim.Id, out var existing);
            var result = IdempotencyClaimPolicy.Decide(existing, claim.RequestFingerprint, nowUtc) switch
            {
                IdempotencyClaimDecision.InsertNew or IdempotencyClaimDecision.ReplaceExisting => ClaimNew(claim),
                IdempotencyClaimDecision.InProgress => new IdempotencyClaimResult(IdempotencyClaimStatus.InProgress, existing!.Clone()),
                IdempotencyClaimDecision.Completed => new IdempotencyClaimResult(IdempotencyClaimStatus.Completed, existing!.Clone()),
                IdempotencyClaimDecision.Mismatch => new IdempotencyClaimResult(IdempotencyClaimStatus.Mismatch, existing!.Clone()),
                _ => throw new InvalidOperationException("Unknown idempotency claim decision.")
            };
            return Task.FromResult(result);
        }
    }

    public Task<bool> TryCompleteAsync(string scopeKey, Guid claimToken, StoredIdempotencyResponse response, DateTimeOffset completedAtUtc, DateTimeOffset expiresAtUtc, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scopeKey);
        ArgumentNullException.ThrowIfNull(response);
        lock (_gate)
        {
            if (!_records.TryGetValue(scopeKey, out var existing)
                || existing.ClaimToken != claimToken
                || !string.Equals(existing.Status, IdempotencyRecord.StatusInProgress, StringComparison.Ordinal)
                || existing.ExpiresAtUtc <= completedAtUtc)
            {
                return Task.FromResult(false);
            }

            existing.Status = IdempotencyRecord.StatusCompleted;
            existing.ResponseStatusCode = response.StatusCode;
            existing.ResponseContentType = response.ContentType;
            existing.ResponseLocation = response.Location;
            existing.ResponseETag = response.ETag;
            existing.ResponseBodyBase64 = Convert.ToBase64String(response.Body);
            existing.ExpiresAtUtc = expiresAtUtc;
            return Task.FromResult(true);
        }
    }

    public Task<bool> TryReleaseAsync(string scopeKey, Guid claimToken, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scopeKey);
        lock (_gate)
        {
            if (!_records.TryGetValue(scopeKey, out var existing)
                || existing.ClaimToken != claimToken
                || !string.Equals(existing.Status, IdempotencyRecord.StatusInProgress, StringComparison.Ordinal))
            {
                return Task.FromResult(false);
            }

            _records.Remove(scopeKey);
            return Task.FromResult(true);
        }
    }

    private IdempotencyClaimResult ClaimNew(IdempotencyRecord claim)
    {
        _records[claim.Id] = claim.Clone();
        return new IdempotencyClaimResult(IdempotencyClaimStatus.Claimed, null);
    }
}
