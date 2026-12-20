namespace TideBid.Api.Idempotency;

internal sealed record IdempotencyClaimResult(IdempotencyClaimStatus Status, IdempotencyRecord? Record);
