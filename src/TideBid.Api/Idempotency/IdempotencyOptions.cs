namespace TideBid.Api.Idempotency;

internal sealed class IdempotencyOptions
{
    public const string SectionName = "Idempotency";

    public TimeSpan Retention { get; set; } = TimeSpan.FromHours(24);

    public TimeSpan LeaseDuration { get; set; } = TimeSpan.FromMinutes(2);

    public int MaxStoredResponseBodyBytes { get; set; } = 64 * 1024;

    public int InProgressRetryAfterSeconds { get; set; } = 5;
}
