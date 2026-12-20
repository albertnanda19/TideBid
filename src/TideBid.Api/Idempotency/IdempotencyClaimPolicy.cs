namespace TideBid.Api.Idempotency;

internal enum IdempotencyClaimDecision
{
    InsertNew,
    ReplaceExisting,
    InProgress,
    Completed,
    Mismatch
}

internal static class IdempotencyClaimPolicy
{
    public static IdempotencyClaimDecision Decide(IdempotencyRecord? existing, string fingerprint, DateTimeOffset nowUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fingerprint);
        if (existing is null)
        {
            return IdempotencyClaimDecision.InsertNew;
        }

        if (existing.ExpiresAtUtc <= nowUtc)
        {
            return IdempotencyClaimDecision.ReplaceExisting;
        }

        if (!string.Equals(existing.RequestFingerprint, fingerprint, StringComparison.Ordinal))
        {
            return IdempotencyClaimDecision.Mismatch;
        }

        if (string.Equals(existing.Status, IdempotencyRecord.StatusCompleted, StringComparison.Ordinal))
        {
            return IdempotencyClaimDecision.Completed;
        }

        return existing.LeaseExpiresAtUtc > nowUtc
            ? IdempotencyClaimDecision.InProgress
            : IdempotencyClaimDecision.ReplaceExisting;
    }
}
