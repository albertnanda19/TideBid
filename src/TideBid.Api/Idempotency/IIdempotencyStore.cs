namespace TideBid.Api.Idempotency;

internal interface IIdempotencyStore
{
    Task<IdempotencyClaimResult> TryClaimAsync(IdempotencyRecord claim, DateTimeOffset nowUtc, CancellationToken cancellationToken);

    Task<bool> TryCompleteAsync(string scopeKey, Guid claimToken, StoredIdempotencyResponse response, DateTimeOffset completedAtUtc, DateTimeOffset expiresAtUtc, CancellationToken cancellationToken);

    Task<bool> TryReleaseAsync(string scopeKey, Guid claimToken, CancellationToken cancellationToken);
}
