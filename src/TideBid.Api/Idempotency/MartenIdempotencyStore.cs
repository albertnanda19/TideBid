using Marten;
using Npgsql;

namespace TideBid.Api.Idempotency;

internal sealed class MartenIdempotencyStore(IDocumentStore store) : IIdempotencyStore
{
    private const int MaxClaimAttempts = 3;

    private readonly IDocumentStore _store = store ?? throw new ArgumentNullException(nameof(store));

    public async Task<IdempotencyClaimResult> TryClaimAsync(IdempotencyRecord claim, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(claim);
        for (int attempt = 0; attempt < MaxClaimAttempts; attempt++)
        {
            try
            {
                using var session = _store.LightweightSession();
                var existing = await session.LoadAsync<IdempotencyRecord>(claim.Id, cancellationToken).ConfigureAwait(false);
                switch (IdempotencyClaimPolicy.Decide(existing, claim.RequestFingerprint, nowUtc))
                {
                    case IdempotencyClaimDecision.InsertNew:
                        session.Insert(claim.Clone());
                        await session.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                        return new IdempotencyClaimResult(IdempotencyClaimStatus.Claimed, null);
                    case IdempotencyClaimDecision.ReplaceExisting:
                        session.Store(claim.Clone());
                        await session.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                        return new IdempotencyClaimResult(IdempotencyClaimStatus.Claimed, null);
                    case IdempotencyClaimDecision.InProgress:
                        return new IdempotencyClaimResult(IdempotencyClaimStatus.InProgress, existing!.Clone());
                    case IdempotencyClaimDecision.Completed:
                        return new IdempotencyClaimResult(IdempotencyClaimStatus.Completed, existing!.Clone());
                    case IdempotencyClaimDecision.Mismatch:
                        return new IdempotencyClaimResult(IdempotencyClaimStatus.Mismatch, existing!.Clone());
                    default:
                        throw new InvalidOperationException("Unknown idempotency claim decision.");
                }
            }
            catch (Exception exception) when (IsUniqueViolation(exception))
            {
                if (attempt == MaxClaimAttempts - 1)
                {
                    throw;
                }
            }
        }

        return new IdempotencyClaimResult(IdempotencyClaimStatus.InProgress, null);
    }

    public async Task<bool> TryCompleteAsync(string scopeKey, Guid claimToken, StoredIdempotencyResponse response, DateTimeOffset completedAtUtc, DateTimeOffset expiresAtUtc, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scopeKey);
        ArgumentNullException.ThrowIfNull(response);
        using var session = _store.LightweightSession();
        var existing = await session.LoadAsync<IdempotencyRecord>(scopeKey, cancellationToken).ConfigureAwait(false);
        if (existing is null
            || existing.ClaimToken != claimToken
            || !string.Equals(existing.Status, IdempotencyRecord.StatusInProgress, StringComparison.Ordinal)
            || existing.ExpiresAtUtc <= completedAtUtc)
        {
            return false;
        }

        existing.Status = IdempotencyRecord.StatusCompleted;
        existing.ResponseStatusCode = response.StatusCode;
        existing.ResponseContentType = response.ContentType;
        existing.ResponseLocation = response.Location;
        existing.ResponseETag = response.ETag;
        existing.ResponseBodyBase64 = Convert.ToBase64String(response.Body);
        existing.ExpiresAtUtc = expiresAtUtc;
        session.Store(existing);
        await session.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    public async Task<bool> TryReleaseAsync(string scopeKey, Guid claimToken, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scopeKey);
        using var session = _store.LightweightSession();
        var existing = await session.LoadAsync<IdempotencyRecord>(scopeKey, cancellationToken).ConfigureAwait(false);
        if (existing is null
            || existing.ClaimToken != claimToken
            || !string.Equals(existing.Status, IdempotencyRecord.StatusInProgress, StringComparison.Ordinal))
        {
            return false;
        }

        session.Delete<IdempotencyRecord>(scopeKey);
        await session.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    private static bool IsUniqueViolation(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgresException
                && string.Equals(postgresException.SqlState, PostgresErrorCodes.UniqueViolation, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
