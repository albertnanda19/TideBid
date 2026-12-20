namespace TideBid.Api.Idempotency;

internal enum IdempotencyClaimStatus
{
    Claimed,
    InProgress,
    Completed,
    Mismatch
}
