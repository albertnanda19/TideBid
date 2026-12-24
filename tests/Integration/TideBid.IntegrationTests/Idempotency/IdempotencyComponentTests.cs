using System.Diagnostics.CodeAnalysis;
using System.Text;
using Microsoft.AspNetCore.Http;
using Shouldly;
using TideBid.Api.Idempotency;

namespace TideBid.IntegrationTests.Idempotency;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Idempotency")]
[Trait("Requirement", "NFR-06")]
public sealed class IdempotencyComponentTests
{
    private static readonly DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ComputeRequestFingerprint_SameInputs_ReturnsSameFingerprint()
    {
        byte[] body = Encoding.UTF8.GetBytes("{\"quantityKg\":10}");

        string first = IdempotencyFingerprint.ComputeRequestFingerprint("POST", "/test/items", "?a=1", "application/json", body);
        string second = IdempotencyFingerprint.ComputeRequestFingerprint("POST", "/test/items", "?a=1", "application/json", body);

        second.ShouldBe(first);
    }

    [Theory]
    [InlineData("method")]
    [InlineData("path")]
    [InlineData("query")]
    [InlineData("contentType")]
    [InlineData("body")]
    public void ComputeRequestFingerprint_DifferentInput_ReturnsDifferentFingerprint(string changed)
    {
        byte[] body = Encoding.UTF8.GetBytes("{\"quantityKg\":10}");
        string baseline = IdempotencyFingerprint.ComputeRequestFingerprint("POST", "/test/items", "?a=1", "application/json", body);

        string changedFingerprint = changed switch
        {
            "method" => IdempotencyFingerprint.ComputeRequestFingerprint("PUT", "/test/items", "?a=1", "application/json", body),
            "path" => IdempotencyFingerprint.ComputeRequestFingerprint("POST", "/test/other", "?a=1", "application/json", body),
            "query" => IdempotencyFingerprint.ComputeRequestFingerprint("POST", "/test/items", "?a=2", "application/json", body),
            "contentType" => IdempotencyFingerprint.ComputeRequestFingerprint("POST", "/test/items", "?a=1", "text/plain", body),
            _ => IdempotencyFingerprint.ComputeRequestFingerprint("POST", "/test/items", "?a=1", "application/json", Encoding.UTF8.GetBytes("{}"))
        };

        changedFingerprint.ShouldNotBe(baseline);
    }

    [Fact]
    public void ComputeScopeKey_DifferentSubject_ReturnsDifferentScopeKey()
    {
        string first = IdempotencyFingerprint.ComputeScopeKey("user-a", "POST", "/test/items", "key-1");
        string second = IdempotencyFingerprint.ComputeScopeKey("user-b", "POST", "/test/items", "key-1");

        second.ShouldNotBe(first);
    }

    [Theory]
    [InlineData(null, "Missing")]
    [InlineData("", "Missing")]
    [InlineData("   ", "Missing")]
    [InlineData("abc-123_XYZ", "Valid")]
    [InlineData("bad key", "Invalid")]
    [InlineData("keyé", "Invalid")]
    public void Validate_Key_ReturnsExpectedResult(string? key, string expected)
    {
        IdempotencyKeyValidator.Validate(key).ShouldBe(Enum.Parse<IdempotencyKeyValidation>(expected));
    }

    [Fact]
    public void Validate_KeyAtMaxLength_ReturnsValidAndAboveMaxLength_ReturnsInvalid()
    {
        IdempotencyKeyValidator.Validate(new string('a', IdempotencyKeyValidator.MaxKeyLength)).ShouldBe(IdempotencyKeyValidation.Valid);
        IdempotencyKeyValidator.Validate(new string('a', IdempotencyKeyValidator.MaxKeyLength + 1)).ShouldBe(IdempotencyKeyValidation.Invalid);
    }

    [Fact]
    public async Task TryClaim_WhileFirstInProgress_ReturnsInProgressAndMismatchForDifferentFingerprint()
    {
        var store = new InMemoryIdempotencyStore();
        var token = Guid.NewGuid();
        var first = await store.TryClaimAsync(Claim("scope-1", "fingerprint-a", token, _now), _now, TestContext.Current.CancellationToken).ConfigureAwait(true);

        var second = await store.TryClaimAsync(Claim("scope-1", "fingerprint-a", Guid.NewGuid(), _now), _now, TestContext.Current.CancellationToken).ConfigureAwait(true);
        var mismatched = await store.TryClaimAsync(Claim("scope-1", "fingerprint-b", Guid.NewGuid(), _now), _now, TestContext.Current.CancellationToken).ConfigureAwait(true);

        first.Status.ShouldBe(IdempotencyClaimStatus.Claimed);
        second.Status.ShouldBe(IdempotencyClaimStatus.InProgress);
        mismatched.Status.ShouldBe(IdempotencyClaimStatus.Mismatch);
    }

    [Fact]
    public async Task TryComplete_WithWrongToken_ReturnsFalseAndWithOwnerToken_ReturnsCompletedOutcome()
    {
        var store = new InMemoryIdempotencyStore();
        var token = Guid.NewGuid();
        var response = new StoredIdempotencyResponse(StatusCodes.Status201Created, "application/json", "/test/items/item-1", "\"item-1\"", Encoding.UTF8.GetBytes("{}"));
        await store.TryClaimAsync(Claim("scope-1", "fingerprint-a", token, _now), _now, TestContext.Current.CancellationToken).ConfigureAwait(true);

        bool wrongToken = await store.TryCompleteAsync("scope-1", Guid.NewGuid(), response, _now, _now.AddHours(24), TestContext.Current.CancellationToken).ConfigureAwait(true);
        bool rightToken = await store.TryCompleteAsync("scope-1", token, response, _now, _now.AddHours(24), TestContext.Current.CancellationToken).ConfigureAwait(true);
        var claim = await store.TryClaimAsync(Claim("scope-1", "fingerprint-a", Guid.NewGuid(), _now), _now, TestContext.Current.CancellationToken).ConfigureAwait(true);

        wrongToken.ShouldBeFalse();
        rightToken.ShouldBeTrue();
        claim.Status.ShouldBe(IdempotencyClaimStatus.Completed);
        claim.Record!.ResponseLocation.ShouldBe("/test/items/item-1");
    }

    [Fact]
    public async Task TryRelease_InProgressClaim_AllowsNewClaimAndCompletedRecordCannotBeReleased()
    {
        var store = new InMemoryIdempotencyStore();
        var token = Guid.NewGuid();
        var response = new StoredIdempotencyResponse(StatusCodes.Status200OK, "application/json", null, null, Encoding.UTF8.GetBytes("{}"));
        await store.TryClaimAsync(Claim("scope-1", "fingerprint-a", token, _now), _now, TestContext.Current.CancellationToken).ConfigureAwait(true);

        bool released = await store.TryReleaseAsync("scope-1", token, TestContext.Current.CancellationToken).ConfigureAwait(true);
        var secondToken = Guid.NewGuid();
        var secondClaim = await store.TryClaimAsync(Claim("scope-1", "fingerprint-a", secondToken, _now), _now, TestContext.Current.CancellationToken).ConfigureAwait(true);
        await store.TryCompleteAsync("scope-1", secondToken, response, _now, _now.AddHours(24), TestContext.Current.CancellationToken).ConfigureAwait(true);
        bool releasedCompleted = await store.TryReleaseAsync("scope-1", secondToken, TestContext.Current.CancellationToken).ConfigureAwait(true);

        released.ShouldBeTrue();
        secondClaim.Status.ShouldBe(IdempotencyClaimStatus.Claimed);
        releasedCompleted.ShouldBeFalse();
    }

    [Fact]
    public async Task TryClaim_AfterLeaseExpiry_TakesOverStaleClaim()
    {
        var store = new InMemoryIdempotencyStore();
        var claim = Claim("scope-1", "fingerprint-a", Guid.NewGuid(), _now);
        await store.TryClaimAsync(claim, _now, TestContext.Current.CancellationToken).ConfigureAwait(true);

        var takeover = await store.TryClaimAsync(Claim("scope-1", "fingerprint-a", Guid.NewGuid(), _now.AddMinutes(3)), _now.AddMinutes(3), TestContext.Current.CancellationToken).ConfigureAwait(true);

        takeover.Status.ShouldBe(IdempotencyClaimStatus.Claimed);
    }

    [Fact]
    public async Task TryClaim_AfterExpiry_ReplacesExpiredRecord()
    {
        var store = new InMemoryIdempotencyStore();
        var token = Guid.NewGuid();
        var response = new StoredIdempotencyResponse(StatusCodes.Status200OK, "application/json", null, null, Encoding.UTF8.GetBytes("{}"));
        await store.TryClaimAsync(Claim("scope-1", "fingerprint-a", token, _now), _now, TestContext.Current.CancellationToken).ConfigureAwait(true);
        await store.TryCompleteAsync("scope-1", token, response, _now, _now.AddHours(24), TestContext.Current.CancellationToken).ConfigureAwait(true);

        var afterExpiry = await store.TryClaimAsync(Claim("scope-1", "fingerprint-a", Guid.NewGuid(), _now.AddHours(25)), _now.AddHours(25), TestContext.Current.CancellationToken).ConfigureAwait(true);

        afterExpiry.Status.ShouldBe(IdempotencyClaimStatus.Claimed);
    }

    [Fact]
    public void Options_DefaultValues_MatchDocumentedDefaults()
    {
        var options = new IdempotencyOptions();

        options.Retention.ShouldBe(TimeSpan.FromHours(24));
        options.LeaseDuration.ShouldBe(TimeSpan.FromMinutes(2));
        options.MaxStoredResponseBodyBytes.ShouldBe(64 * 1024);
        options.InProgressRetryAfterSeconds.ShouldBe(5);
    }

    private static IdempotencyRecord Claim(string scopeKey, string fingerprint, Guid token, DateTimeOffset now) => new()
    {
        Id = scopeKey,
        RequestFingerprint = fingerprint,
        Status = IdempotencyRecord.StatusInProgress,
        ClaimToken = token,
        CreatedAtUtc = now,
        LeaseExpiresAtUtc = now.AddMinutes(2),
        ExpiresAtUtc = now.AddHours(24)
    };
}
