namespace TideBid.Api.Messaging;

internal sealed class MessagingOptions
{
    public const string SectionName = "Messaging";

    public int[] RetryDelayMilliseconds { get; set; } = [100, 500, 2000];
}
