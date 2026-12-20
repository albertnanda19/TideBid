namespace TideBid.Api.Idempotency;

internal sealed class IdempotencyRecord
{
    public const string StatusInProgress = "InProgress";

    public const string StatusCompleted = "Completed";

    public string Id { get; set; } = string.Empty;

    public string RequestFingerprint { get; set; } = string.Empty;

    public string Status { get; set; } = StatusInProgress;

    public Guid ClaimToken { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset LeaseExpiresAtUtc { get; set; }

    public DateTimeOffset ExpiresAtUtc { get; set; }

    public int? ResponseStatusCode { get; set; }

    public string? ResponseContentType { get; set; }

    public string? ResponseLocation { get; set; }

    public string? ResponseETag { get; set; }

    public string? ResponseBodyBase64 { get; set; }

    public IdempotencyRecord Clone() => new()
    {
        Id = Id,
        RequestFingerprint = RequestFingerprint,
        Status = Status,
        ClaimToken = ClaimToken,
        CreatedAtUtc = CreatedAtUtc,
        LeaseExpiresAtUtc = LeaseExpiresAtUtc,
        ExpiresAtUtc = ExpiresAtUtc,
        ResponseStatusCode = ResponseStatusCode,
        ResponseContentType = ResponseContentType,
        ResponseLocation = ResponseLocation,
        ResponseETag = ResponseETag,
        ResponseBodyBase64 = ResponseBodyBase64
    };
}
