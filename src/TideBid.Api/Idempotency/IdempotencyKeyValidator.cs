namespace TideBid.Api.Idempotency;

internal enum IdempotencyKeyValidation
{
    Valid,
    Missing,
    Invalid
}

internal static class IdempotencyKeyValidator
{
    public const int MaxKeyLength = 128;

    public static IdempotencyKeyValidation Validate(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return IdempotencyKeyValidation.Missing;
        }

        if (key.Length > MaxKeyLength)
        {
            return IdempotencyKeyValidation.Invalid;
        }

        foreach (char character in key)
        {
            if (character is < (char)0x21 or > (char)0x7E)
            {
                return IdempotencyKeyValidation.Invalid;
            }
        }

        return IdempotencyKeyValidation.Valid;
    }
}
