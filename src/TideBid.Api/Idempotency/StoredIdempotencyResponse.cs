namespace TideBid.Api.Idempotency;

internal sealed record StoredIdempotencyResponse(
    int StatusCode,
    string? ContentType,
    string? Location,
    string? ETag,
    byte[] Body);
