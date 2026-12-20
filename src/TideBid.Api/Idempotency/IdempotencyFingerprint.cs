using System.Security.Cryptography;
using System.Text;

namespace TideBid.Api.Idempotency;

internal static class IdempotencyFingerprint
{
    private static readonly byte[] FieldSeparator = [0];

    public static string ComputeScopeKey(string subject, string method, string routePattern, string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(method);
        ArgumentException.ThrowIfNullOrWhiteSpace(routePattern);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        try
        {
            AppendField(hash, subject);
            AppendField(hash, method);
            AppendField(hash, routePattern);
            AppendField(hash, key);
            return Convert.ToHexString(hash.GetCurrentHash());
        }
        finally
        {
            hash.Dispose();
        }
    }

    public static string ComputeRequestFingerprint(string method, string path, string queryString, string contentType, ReadOnlySpan<byte> body)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(method);
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(queryString);
        ArgumentNullException.ThrowIfNull(contentType);

        var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        try
        {
            AppendField(hash, method);
            AppendField(hash, path);
            AppendField(hash, queryString);
            AppendField(hash, contentType);
            hash.AppendData(FieldSeparator);
            hash.AppendData(body);
            return Convert.ToHexString(hash.GetCurrentHash());
        }
        finally
        {
            hash.Dispose();
        }
    }

    private static void AppendField(IncrementalHash hash, string value)
    {
        hash.AppendData(Encoding.UTF8.GetBytes(value));
        hash.AppendData(FieldSeparator);
    }
}
