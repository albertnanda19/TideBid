namespace TideBid.Api.Idempotency;

internal static class IdempotencyConstants
{
    public const string HeaderName = "Idempotency-Key";

    public const string ReplayedHeaderName = "Idempotency-Replayed";

    public const string ReplayedHeaderValue = "true";

    public const string KeyMissingCode = "Idempotency.KeyMissing";

    public const string KeyInvalidCode = "Idempotency.KeyInvalid";

    public const string KeyReuseMismatchCode = "Idempotency.KeyReuseMismatch";

    public const string RequestInProgressCode = "Idempotency.RequestInProgress";

    public const string SubjectRequiredCode = "Idempotency.SubjectRequired";

    public const string SchemaName = "idempotency";
}
